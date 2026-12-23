using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Net.Mime;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace InsightHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AnalysisProxyController : ControllerBase
{
    private readonly HttpClient _httpClient;
    private readonly string _daBaseUrl;
    private readonly IUserSubmissionService _userSubmissionService;
    private readonly ILogger<AnalysisProxyController> _logger;

    // The mobile app gives up after 10 seconds, so answer before that.
    private static readonly TimeSpan AnalyticsTimeout = TimeSpan.FromSeconds(8);

    public AnalysisProxyController(
        IUserSubmissionService userSubmissionService,
        IHttpClientFactory httpClientFactory,
        IOptions<DataAnalysisSettings> settings,
        ILogger<AnalysisProxyController> logger)
    {
        _httpClient = httpClientFactory.CreateClient();
        _httpClient.Timeout = AnalyticsTimeout;
        _logger = logger;
        _daBaseUrl = settings.Value.BaseUrl;
        _userSubmissionService = userSubmissionService;
    }

    [Authorize]
    [HttpGet("home")]
    public async Task<IActionResult> Home()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        var filters = new Dictionary<string, List<string>>();
        var trackName = await _userSubmissionService.GetTrackNameAsync(userId);
        if (trackName != null)
            filters["field_label"] = [ToAnalyticsLabel(trackName)];

        var requestBody = new { filters };

        var json = JsonSerializer.Serialize(requestBody);
        return await ForwardAsync("home", json);
    }


    [Authorize]
    [HttpPost("explore")]
    public async Task<IActionResult> Explore([FromBody] ExploreRequestDto requestBody)
    {
        if (string.IsNullOrWhiteSpace(requestBody.Filters.Title?.Contains))
            requestBody.Filters.Title = null;

        if (requestBody.Filters.FieldLabel != null && !requestBody.Filters.FieldLabel.Any())
            requestBody.Filters.FieldLabel = null;

        if (requestBody.Filters.SalaryAvg != null)
        {
            var min = requestBody.Filters.SalaryAvg.Min ?? 0;
            var max = requestBody.Filters.SalaryAvg.Max ?? 0;

            if (min < 0 || max < 0)
                return BadRequest(new { message = "Salary values must be positive." });

            if (requestBody.Filters.SalaryAvg.Max != null && min > max)
                return BadRequest(new { message = "The minimum salary cannot be higher than the maximum." });

            if (min == 0 && max == 0)
                requestBody.Filters.SalaryAvg = null;
        }

        var json = JsonSerializer.Serialize(requestBody, new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });

        return await ForwardAsync("explore", json);
    }

    /// <summary>The analytics data uses another spelling for this one track.</summary>
    private static string ToAnalyticsLabel(string trackName) =>
        trackName == "QA/Testing" ? "Q/A Testing" : trackName;

    private async Task<IActionResult> ForwardAsync(string page, string json)
    {
        var content = new StringContent(json, Encoding.UTF8, MediaTypeNames.Application.Json);

        try
        {
            using var response = await _httpClient.PostAsync($"{_daBaseUrl}/api/{page}", content, HttpContext.RequestAborted);
            var responseData = await response.Content.ReadAsStringAsync(HttpContext.RequestAborted);

            if (response.IsSuccessStatusCode && IsSuccessPayload(responseData))
                return Content(responseData, "application/json");

            _logger.LogError("Analytics {Page} failed with status {StatusCode}", page, (int)response.StatusCode);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Analytics {Page} could not be reached", page);
        }
        catch (TaskCanceledException ex) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogError(ex, "Analytics {Page} timed out", page);
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { message = "The analytics service took too long to respond. Please try again later." });
        }

        return StatusCode(StatusCodes.Status502BadGateway, new { message = "The analytics service is not available right now. Please try again later." });
    }

    /// <summary>The analytics service reports its own failures as HTTP 200 with "status": "error".</summary>
    private static bool IsSuccessPayload(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("status", out var status)
                && status.ValueKind == JsonValueKind.String
                && status.GetString() == "success";
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

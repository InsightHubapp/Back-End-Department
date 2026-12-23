using InsightHub.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using System.Net;

namespace InsightHub.Infrastructure.Services;

public class AdzunaService : IAdzunaService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;

    public AdzunaService(HttpClient httpClient, IConfiguration config)
    {
        _httpClient = httpClient;
        _config = config;
    }

    /// <summary>Temporary errors are tried again. Throws when there is still no answer.</summary>
    public async Task<string> GetJobs(string what, int page)
    {
        var appId = _config["Adzuna:AppId"];
        var appKey = _config["Adzuna:AppKey"];
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appKey))
            throw new InvalidOperationException("The Adzuna keys are missing.");

        var url = $"https://api.adzuna.com/v1/api/jobs/gb/search/{page}?app_id={appId}&app_key={appKey}&what={Uri.EscapeDataString(what)}&results_per_page=50";

        const int maxAttempts = 3;
        var delay = TimeSpan.FromSeconds(5);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var response = await _httpClient.GetAsync(url);

                // A sync sends dozens of requests in a row, so it can reach a limit per minute.
                if (response.StatusCode == HttpStatusCode.TooManyRequests && attempt < maxAttempts)
                {
                    await Task.Delay(GetRetryDelay(response));
                    continue;
                }

                response.EnsureSuccessStatusCode();

                var bytes = await response.Content.ReadAsByteArrayAsync();
                return System.Text.Encoding.UTF8.GetString(bytes);
            }
            catch (Exception ex) when (attempt < maxAttempts && IsTemporary(ex))
            {
                await Task.Delay(delay);
                delay *= 2;
            }
        }
    }

    private static TimeSpan GetRetryDelay(HttpResponseMessage response)
    {
        var delay = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromMinutes(1);
        return delay < TimeSpan.FromMinutes(2) ? delay : TimeSpan.FromMinutes(2);
    }

    // A TaskCanceledException here is the HttpClient timeout. No status code means that the connection failed.
    private static bool IsTemporary(Exception ex) =>
        ex is TaskCanceledException
        || ex is HttpRequestException http
            && (http.StatusCode is null or HttpStatusCode.RequestTimeout
                || (int)http.StatusCode >= 500);
}

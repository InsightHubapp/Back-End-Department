using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace InsightHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting(RateLimitPolicies.PublicLists)]
[Authorize]
public class NewsController : ControllerBase
{
    private readonly INewsQuery _query;

    public NewsController(INewsQuery query)
    {
        _query = query;
    }

    [HttpPost]
    public async Task<IActionResult> GetArticles([FromBody] List<CategoryFilter> userTracks, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
    {
        if (userTracks.Count == 0 || userTracks.Any(t => t == null))
        {
            return BadRequest(new { message = "At least one category is required." });
        }

        var categories = userTracks
            .Select(t => t.CategoryName)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToArray();

        var result = await _query.GetArticlesAsync(categories, page, pageSize, HttpContext.RequestAborted);
        return Ok(result);
    }
}

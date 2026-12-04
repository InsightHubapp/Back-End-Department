using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InsightHub.API.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class NewsController : ControllerBase
{
    private const int MaxPageSize = 50;
    private const int MaxPage = 10_000;

    private readonly INewsQuery _query;

    public NewsController(INewsQuery query)
    {
        _query = query;
    }

    [HttpPost]
    public async Task<IActionResult> GetArticles([FromBody] List<FelteredTracks> userTracks, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
    {
        if (userTracks == null || userTracks.Count == 0)
        {
            return BadRequest("No tracks provided.");
        }

        if (page < 1 || page > MaxPage)
        {
            return BadRequest($"page must be between 1 and {MaxPage}.");
        }

        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            return BadRequest($"pageSize must be between 1 and {MaxPageSize}.");
        }

        var categories = userTracks
            .Select(t => t.CategoryName)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToArray();

        var result = await _query.GetArticlesAsync(categories, page, pageSize, HttpContext.RequestAborted);
        return Ok(result);
    }
}

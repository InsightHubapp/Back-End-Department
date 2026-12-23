using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace InsightHub.API.Controllers;

[ApiController]
[Route("api/JobsOffers")]
[EnableRateLimiting(RateLimitPolicies.PublicLists)]
[Authorize]
public class JobOffersController : ControllerBase
{
    private readonly IJobOffersQuery _query;

    public JobOffersController(IJobOffersQuery query)
    {
        _query = query;
    }

    [HttpPost]
    public async Task<IActionResult> GetRelatedJobs([FromBody] List<CategoryFilter> userTracks, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
    {
        if (userTracks.Count == 0 || userTracks.Any(t => t == null))
        {
            return BadRequest(new { message = "At least one category is required." });
        }

        var categories = userTracks
            .Select(ut => ut.CategoryName)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToArray();

        var result = await _query.GetRelatedJobsAsync(categories, page, pageSize, HttpContext.RequestAborted);
        return Ok(result);
    }
}

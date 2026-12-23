using InsightHub.Application;
using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace InsightHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting(RateLimitPolicies.CareerQuiz)]
[Authorize]
public class CareerQuizController : ControllerBase
{
    private readonly ICareerQuizService _careerQuizService;

    public CareerQuizController(ICareerQuizService careerQuizService)
    {
        _careerQuizService = careerQuizService;
    }

    [HttpGet("questions")]
    public IActionResult GetQuestions()
    {
        return Ok(_careerQuizService.GetQuestions());
    }

    [HttpPost("full-match")]
    public async Task<IActionResult> FullMatch([FromBody] SubmitFullMatchViewModel model)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        if (model.Answers.Any(a => a == null))
        {
            return BadRequest(new { message = "One or more answers are empty." });
        }

        try
        {
            var results = await _careerQuizService.GetMatchResultAsync(userId, model);
            return Ok(results);
        }
        catch (RequestRejectedException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("result")]
    public async Task<IActionResult> GetResult()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var result = await _careerQuizService.GetStoredResultAsync(userId);
        if (result == null)
        {
            return NotFound(new { message = "No result found. Please complete the career quiz first." });
        }

        return Ok(result);
    }
}

using InsightHub.Application;
using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InsightHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InterviewQuizController : ControllerBase
{
    private readonly IInterviewQuizService _interviewQuizService;

    public InterviewQuizController(IInterviewQuizService interviewQuizService)
    {
        _interviewQuizService = interviewQuizService;
    }
    [Authorize]
    [HttpPost("Questions")]
    public async Task<IActionResult> GetByTrack([FromBody] QuizCategoryVM trackName)
    {
        if (string.IsNullOrWhiteSpace(trackName.TrackName))
        {
            return BadRequest(new { message = "TrackName is required." });
        }

        var questions = await _interviewQuizService.GetByTrackAsync(trackName.TrackName, HttpContext.RequestAborted);
        if (questions.Count == 0)
        {
            return NotFound(new { message = $"No questions found for track: {trackName.TrackName}" });
        }

        return Ok(questions);
    }
    [Authorize]
    [HttpPost("Submit")]
    public async Task<IActionResult> SubmitAnswers([FromBody] SubmitAnswersVM submission)
    {
        if (submission.Answers.Count == 0 || submission.Answers.Any(a => a == null))
        {
            return BadRequest(new { message = "No answers provided." });
        }

        try
        {
            return Ok(await _interviewQuizService.SubmitAnswersAsync(submission, HttpContext.RequestAborted));
        }
        catch (RequestRejectedException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}

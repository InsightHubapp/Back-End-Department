using InsightHub.Application;
using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using InsightHub.Domain.Entities;
using InsightHub.Domain.Enums;
using InsightHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InsightHub.Infrastructure.Services;

public class SurveyService : ISurveyService
{
    private readonly AppDbContext _db;

    public SurveyService(AppDbContext db)
    {
        _db = db;
    }

    private IQueryable<Question> SurveyQuestions =>
        _db.Questions.Where(q => q.Id >= 101 && q.Id <= 120 && !q.IsCareerQuiz);

    public async Task<(bool Success, string? ErrorMessage, List<QuestionViewModel>? Data)> GetQuestionsAsync(string userId)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user == null)
            throw new UnauthorizedAccessException("Unauthorized");

        if (!user.IsEmployed)
            throw new RequestRejectedException("User Must Be Employed.");

        if (user.HasCompletedAssessment)
            return (false, "You have already completed the assessment.", null);

        var questions = await SurveyQuestions
            .Include(q => q.Options)
            .OrderBy(q => q.Order)
            .Select(q => new QuestionViewModel
            {
                Id = q.Id,
                Text = q.Text,
                Type = q.Type == QuestionType.MultiChoice ? "Choice" : q.Type.ToString(),
                MaxValue = q.MaxValue,
                Options = q.Options.Select(o => new OptionViewModel
                {
                    Id = o.Id,
                    Text = o.Text,
                    NumericValue = o.NumericValue
                }).ToList()
            })
            .ToListAsync();

        return (true, "Success", questions);
    }

    public async Task<(bool Success, string? ErrorMessage)> SubmitAsync(string userId, SubmitSurveyViewModel model)
    {
        // The locked user row makes a double tap wait here, and then see that the survey is already completed.
        await using var transaction = await _db.Database.BeginTransactionAsync();
        var user = await _db.LockUserAsync(userId);
        if (user == null)
            throw new UnauthorizedAccessException("Unauthorized");

        if (user.IsEmployed && user.TrackId == null)
            return (false, "Employed user must have a TrackId assigned.");

        if (!user.IsEmployed)
            return (false, "User Must Be Employed.");

        if (user.HasCompletedAssessment)
            return (false, "You have already completed the assessment.");

        var questions = await SurveyQuestions.AsNoTracking().ToDictionaryAsync(q => q.Id);

        if (model.Answers.Any(a => a == null || !questions.ContainsKey(a.QuestionId)))
            return (false, "One or more questions are invalid.");

        if (model.Answers.Count != questions.Count
            || model.Answers.DistinctBy(a => a.QuestionId).Count() != questions.Count)
            return (false, "Every survey question must be answered exactly once.");

        if (model.Answers.Any(a => a.AnswerValue < 1 || a.AnswerValue > (questions[a.QuestionId].MaxValue ?? 5)))
            return (false, "One or more answers are out of range.");

        foreach (var answer in model.Answers)
        {
            var existing = await _db.SurveyResponses
                .FirstOrDefaultAsync(r => r.UserId == userId && r.QuestionId == answer.QuestionId);

            if (existing != null)
            {
                existing.AnswerValue = answer.AnswerValue;
            }
            else
            {
                _db.SurveyResponses.Add(new SurveyResponse
                {
                    UserId = userId,
                    QuestionId = answer.QuestionId,
                    AnswerValue = answer.AnswerValue
                });
            }
        }

        user.HasCompletedAssessment = true;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, null);
    }
}

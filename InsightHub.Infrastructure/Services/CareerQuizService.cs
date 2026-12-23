using InsightHub.Application;
using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using InsightHub.Domain.Entities;
using InsightHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InsightHub.Infrastructure.Services;

public class CareerQuizService : ICareerQuizService
{
    private readonly AppDbContext _db;
    private const string EmployedMessage = "This endpoint is for non-employed users only.";

    public CareerQuizService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Activities first, because they are the easiest to answer, and statements about the person last.</summary>
    public List<CareerQuizQuestionViewModel> GetQuestions() =>
        Shuffle(CareerQuizCatalog.Interests).Select(q => ToViewModel(q, q.Choices))
            .Concat(Shuffle(CareerQuizCatalog.Scenarios).Select(q => ToViewModel(q, Shuffle(q.Choices))))
            .Concat(Shuffle(CareerQuizCatalog.WorkStyle).Select(q => ToViewModel(q, q.Choices)))
            .ToList();

    private static T[] Shuffle<T>(IEnumerable<T> items) => items.OrderBy(_ => Random.Shared.Next()).ToArray();

    private static CareerQuizQuestionViewModel ToViewModel(QuizQuestion question, IEnumerable<QuizChoice> choices) => new()
    {
        Id = question.Id,
        Text = question.Text,
        Type = "Choice",
        Options = choices
            .Select(c => new CareerQuizQuestionOptionViewModel { Id = question.Id * 10 + c.Value, Text = c.Text, NumericValue = c.Value })
            .ToList()
    };

    public async Task<CareerQuizStoredResultViewModel?> GetStoredResultAsync(string userId)
    {
        var result = await _db.QuizResults
            .AsNoTracking()
            .Include(r => r.Tracks)
            .FirstOrDefaultAsync(r => r.UserId == userId);

        return result == null ? null : ToViewModel(result);
    }

    private static CareerQuizStoredResultViewModel ToViewModel(QuizResult result)
    {
        var tracks = result.Tracks
            .OrderByDescending(t => t.CombinedScore)
            .ThenByDescending(t => t.TrackSimilarityScore)
            .ThenBy(t => t.TrackId)
            .ToList();

        return new CareerQuizStoredResultViewModel
        {
            Id = result.Id,
            CreatedAt = result.CreatedAt,
            Message = BuildMessage(result.Clarity, tracks.Select(t => t.TrackName).ToList()),
            Clarity = result.Clarity,
            TopTracks = tracks.Select(t => new CareerQuizStoredTrackViewModel
            {
                Track = new CareerQuizStoredTrackInfoViewModel
                {
                    TrackId = t.TrackId,
                    TrackName = t.TrackName,
                    Description = t.Description,
                    RequiredSkills = t.RequiredSkills,
                    Score = t.Score,
                    MaxScore = t.MaxScore,
                    CombinedScore = t.CombinedScore,
                    Percentage = t.Percentage
                },
                TrackSimilarityScore = t.TrackSimilarityScore,
                CombinedScore = t.CombinedScore,
                SimilarityMessage = t.SimilarityMessage,
                Reasons = t.Reasons,
                WatchOut = t.WatchOut,
                MarketInsights = new CareerQuizStoredMarketInsightsViewModel
                {
                    TotalEmployeesInTrack = t.TotalEmployeesInTrack,
                    AvgTechnicalLevel = t.AvgTechnicalLevel,
                    AvgSoftSkills = t.AvgSoftSkills,
                    AvgSalarySatisfaction = t.AvgSalarySatisfaction,
                    AvgWorkLifeBalance = t.AvgWorkLifeBalance,
                    MostCommonEnvironment = t.MostCommonEnvironment,
                    MostCommonCompanySize = t.MostCommonCompanySize,
                    AvgYearsExperience = t.AvgYearsExperience,
                    AvgConsistency = t.AvgConsistency,
                    AvgAdaptability = t.AvgAdaptability,
                    AvgTeamwork = t.AvgTeamwork,
                    AvgProblemSolving = t.AvgProblemSolving,
                    AvgLearningProactivity = t.AvgLearningProactivity,
                    AvgCommunication = t.AvgCommunication,
                    AvgPrioritization = t.AvgPrioritization,
                    AvgOwnership = t.AvgOwnership,
                    AvgCollaboration = t.AvgCollaboration,
                    AvgResilience = t.AvgResilience
                }
            }).ToList()
        };
    }

    public async Task<CareerQuizStoredResultViewModel> GetMatchResultAsync(string userId, SubmitFullMatchViewModel model)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            throw new RequestRejectedException("Unauthorized user.");
        }

        if (user.IsEmployed)
        {
            throw new RequestRejectedException(EmployedMessage);
        }

        if (model.Answers.Any(a => !CareerQuizCatalog.Contains(a.QuestionId)))
        {
            // An app that loaded the questions before an update sends their old ids.
            throw new RequestRejectedException("The quiz has changed. Please start it again.");
        }

        var questionCount = CareerQuizCatalog.Questions.Count;
        if (model.Answers.Count != questionCount || model.Answers.DistinctBy(a => a.QuestionId).Count() != questionCount)
        {
            throw new RequestRejectedException("Every quiz question must be answered exactly once.");
        }

        if (model.Answers.Any(a => !CareerQuizCatalog.IsValidAnswer(a.QuestionId, a.AnswerValue)))
        {
            throw new RequestRejectedException("One or more answers are out of range.");
        }

        var answers = model.Answers.ToDictionary(a => a.QuestionId, a => a.AnswerValue);
        var outcome = CareerQuizScorer.Score(answers);

        var tracks = await _db.Tracks.AsNoTracking().ToDictionaryAsync(t => t.Id);
        var marketAnswers = await GetMarketAnswersAsync();
        var marketEmployees = await GetMarketEmployeesAsync();

        var result = new QuizResult
        {
            UserId = userId,
            CreatedAt = DateTime.UtcNow,
            Clarity = outcome.Clarity,
            Tracks = outcome.Tracks
                .Select(t => ToResultTrack(
                    t, tracks[t.TrackId], marketEmployees.GetValueOrDefault(t.TrackId), marketAnswers[t.TrackId].ToList()))
                .ToList()
        };

        await SaveAsync(userId, answers, result);

        return ToViewModel(result);
    }

    private static string BuildMessage(string clarity, List<string> trackNames) => (clarity, trackNames) switch
    {
        (_, []) => "No track stood out. Retake the quiz and mark what you like, even if you like it only a little.",
        (QuizClarity.Clear, [var first, ..]) => $"Your answers point clearly to {first}.",
        (QuizClarity.Moderate, [var first, _, ..]) => $"{first} fits your answers best. Look at the others too.",
        (QuizClarity.Close, [var first, var second, ..]) => $"Your answers do not clearly separate {first} and {second}. Compare both before you choose.",
        (QuizClarity.Moderate or QuizClarity.Close, [var first]) => $"{first} fits your answers best, but not by much.",
        _ => $"Top recommendation: {trackNames[0]}."
    };

    /// <summary>
    /// Saves the answers and the result together. The locked user row makes parallel submissions of one user wait
    /// for each other. The market data is read before this, so the lock is short.
    /// </summary>
    private async Task SaveAsync(string userId, Dictionary<int, int> answers, QuizResult result)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();

        var user = await _db.LockUserAsync(userId)
            ?? throw new RequestRejectedException("Unauthorized user.");
        if (user.IsEmployed)
        {
            throw new RequestRejectedException(EmployedMessage);
        }

        user.HasCompletedAssessment = true;

        // Someone who is not employed has only quiz answers. Those of the old quiz or an earlier attempt are not kept.
        await _db.SurveyResponses.Where(r => r.UserId == userId).ExecuteDeleteAsync();
        await _db.QuizResults.Where(r => r.UserId == userId).ExecuteDeleteAsync();

        _db.SurveyResponses.AddRange(answers.Select(a => new SurveyResponse
        {
            UserId = userId,
            QuestionId = a.Key,
            AnswerValue = a.Value
        }));
        _db.QuizResults.Add(result);

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    /// <summary>How many employees of each track gave each answer. Counted in SQL, so it stays a few hundred rows.</summary>
    private async Task<ILookup<int, MarketAnswer>> GetMarketAnswersAsync()
    {
        var answers = await _db.SurveyResponses.AsNoTracking()
            .Where(r => r.QuestionId >= 101 && r.QuestionId <= 120)
            .Join(
                _db.Users.Where(u => u.IsEmployed && u.TrackId != null),
                r => r.UserId,
                u => u.Id,
                (r, u) => new { u.TrackId, r.QuestionId, r.AnswerValue })
            .GroupBy(r => new { r.TrackId, r.QuestionId, r.AnswerValue })
            .Select(g => new { g.Key.TrackId, g.Key.QuestionId, g.Key.AnswerValue, Count = g.Count() })
            .ToListAsync();

        return answers.ToLookup(a => a.TrackId!.Value, a => new MarketAnswer(a.QuestionId, a.AnswerValue, a.Count));
    }

    private sealed record MarketEmployees(int Count, double AverageYearsExperience);

    private async Task<Dictionary<int, MarketEmployees>> GetMarketEmployeesAsync()
    {
        var tracks = await _db.Users.AsNoTracking()
            .Where(u => u.IsEmployed && u.TrackId != null)
            .GroupBy(u => u.TrackId)
            .Select(g => new
            {
                TrackId = g.Key,
                Count = g.Count(),
                WithExperience = g.Count(u => u.YearsExperience != null),
                TotalYears = g.Sum(u => (long)(u.YearsExperience ?? 0))
            })
            .ToListAsync();

        return tracks.ToDictionary(
            t => t.TrackId!.Value,
            t => new MarketEmployees(
                t.Count,
                t.WithExperience == 0 ? 0 : Math.Round((double)t.TotalYears / t.WithExperience, 1)));
    }

    private static QuizResultTrack ToResultTrack(TrackScore score, Track track, MarketEmployees? employees, List<MarketAnswer> answers)
    {
        var result = new QuizResultTrack
        {
            TrackId = track.Id,
            TrackName = track.Name,
            Description = track.Description,
            RequiredSkills = track.RequiredSkills,
            Score = score.InterestPoints,
            MaxScore = CareerQuizScorer.MaximumInterestPoints,
            Percentage = Math.Round(100.0 * score.InterestPoints / CareerQuizScorer.MaximumInterestPoints, 1),
            CombinedScore = score.Score,
            TrackSimilarityScore = score.WorkStyle,
            SimilarityMessage = string.Join(" ", score.Reasons),
            Reasons = [.. score.Reasons],
            WatchOut = score.WatchOut,
            MostCommonEnvironment = "N/A",
            MostCommonCompanySize = "N/A"
        };

        // With too few respondents, the averages would reveal the answers of single people.
        if (employees == null || !MarketStatistics.HasEnoughRespondents(answers))
        {
            return result;
        }

        double GetAvg(int questionId) => Math.Round(MarketStatistics.Average(answers, questionId) ?? 0, 1);
        int GetMode(int questionId) => MarketStatistics.MostCommon(answers, questionId) ?? 0;

        result.TotalEmployeesInTrack = employees.Count;
        result.AvgYearsExperience = employees.AverageYearsExperience;
        result.AvgTechnicalLevel = GetAvg(116);
        result.AvgSoftSkills = GetAvg(117);
        result.AvgSalarySatisfaction = GetAvg(118);
        result.AvgWorkLifeBalance = GetAvg(119);
        result.MostCommonEnvironment = MarketStatistics.MapEnvironment(GetMode(113));
        result.MostCommonCompanySize = MarketStatistics.MapCompanySize(GetMode(114));
        result.AvgConsistency = GetAvg(101);
        result.AvgAdaptability = GetAvg(102);
        result.AvgTeamwork = GetAvg(103);
        result.AvgProblemSolving = GetAvg(104);
        result.AvgLearningProactivity = GetAvg(105);
        result.AvgCommunication = GetAvg(106);
        result.AvgPrioritization = GetAvg(107);
        result.AvgOwnership = GetAvg(108);
        result.AvgCollaboration = GetAvg(109);
        result.AvgResilience = GetAvg(110);
        return result;
    }
}

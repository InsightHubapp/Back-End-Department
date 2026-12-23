using InsightHub.Infrastructure.Services;

namespace InsightHub.Tests;

/// <summary>Complete and valid answers for the survey (101-120) and the career quiz (201-245).</summary>
public static class Answers
{
    public static object Survey(int value = 3) => Body(Enumerable.Range(101, 20), _ => value);

    /// <summary>The answers of a person who likes one track and nothing else.</summary>
    public static object Quiz(int likedTrack) => Quiz(
        q => q.TrackId == likedTrack ? 5 : 1,
        q => q.Choices.FirstOrDefault(c => c.TrackId == likedTrack)?.Value ?? 1);

    public static object Quiz(Func<InterestQuestion, int> interest, Func<ScenarioQuestion, int>? scenario = null) =>
        Body(CareerQuizCatalog.Questions.Select(q => q.Id), id => CareerQuizCatalog.Questions.Single(q => q.Id == id) switch
        {
            InterestQuestion question => interest(question),
            ScenarioQuestion question => scenario?.Invoke(question) ?? 1,
            _ => 3
        });

    public static object Body(IEnumerable<int> questionIds, Func<int, int> value) =>
        new { answers = questionIds.Select(id => new { questionId = id, answerValue = value(id) }) };
}

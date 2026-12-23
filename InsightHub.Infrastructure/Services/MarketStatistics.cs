namespace InsightHub.Infrastructure.Services;

/// <summary>How many employees of a track gave this value as their answer.</summary>
public record MarketAnswer(int QuestionId, int Value, int Count);

/// <summary>Summaries of the employee survey. They are shown with a recommendation, but do not influence it.</summary>
public static class MarketStatistics
{
    public static double? Average(IReadOnlyCollection<MarketAnswer> answers, int questionId)
    {
        var matching = answers.Where(a => a.QuestionId == questionId).ToList();
        return matching.Count == 0
            ? null
            : matching.Sum(a => (double)a.Value * a.Count) / matching.Sum(a => a.Count);
    }

    /// <summary>On a tie the smaller value wins, so the same data always gives the same result.</summary>
    public static int? MostCommon(IReadOnlyCollection<MarketAnswer> answers, int questionId)
    {
        return answers
            .Where(a => a.QuestionId == questionId)
            .OrderByDescending(a => a.Count)
            .ThenBy(a => a.Value)
            .FirstOrDefault()
            ?.Value;
    }

    /// <summary>The fewest survey respondents whose combined answers may be used or shown.</summary>
    public const int MinimumRespondents = 5;

    public static bool HasEnoughRespondents(IReadOnlyCollection<MarketAnswer> answers) =>
        answers.Count > 0
        && answers.GroupBy(a => a.QuestionId).Min(question => question.Sum(a => a.Count)) >= MinimumRespondents;

    public static string MapEnvironment(int value)
    {
        return value switch
        {
            1 => "Remote",
            2 => "Office",
            3 => "Hybrid",
            _ => "N/A"
        };
    }

    public static string MapCompanySize(int value)
    {
        return value switch
        {
            1 => "Startup",
            2 => "Mid-size",
            3 => "Corporate",
            _ => "N/A"
        };
    }
}

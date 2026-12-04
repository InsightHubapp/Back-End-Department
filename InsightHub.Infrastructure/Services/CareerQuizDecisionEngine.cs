using InsightHub.Domain.Entities;
using InsightHub.Domain.Enums;

namespace InsightHub.Infrastructure.Services;

public static class CareerQuizDecisionEngine
{
    private static readonly Dictionary<int, double> QuestionWeights = new()
    {
        { 111, 1.5 },  // Field Alignment
        { 112, 0.8 },  // Experience Level
        { 113, 0.7 },  // Work Environment
        { 114, 0.7 },  // Company Size
        { 115, 0.5 },  // Role Style
        { 116, 2.0 },  // Technical Level — الأهم
        { 117, 1.5 },  // Soft Skills
        { 118, 1.0 },  // Salary Satisfaction
        { 119, 1.0 },  // Work Life Balance
        { 120, 1.0 },  // Career Direction
    };

    /// <summary>Scale questions without a MaxValue are treated as 1-5.</summary>
    public const int DefaultScaleMax = 5;

    public static bool HasAllSharedAnswers(IReadOnlyDictionary<int, int> submittedAnswerMap, IReadOnlyCollection<int> sharedQuestionIds)
    {
        return sharedQuestionIds.All(submittedAnswerMap.ContainsKey);
    }

    public static string? ValidateAnswer(Question question, int value)
    {
        if (question.Type == QuestionType.YesNo && value is not (0 or 1))
        {
            return "Invalid YesNo";
        }

        if (question.Type == QuestionType.Scale && (value < 1 || value > (question.MaxValue ?? DefaultScaleMax)))
        {
            return "Scale out of range";
        }

        return null;
    }

    public static Dictionary<int, double> BuildGraduateSharedVector(
        IReadOnlyDictionary<int, int> answers,
        IReadOnlyCollection<int> sharedQuestionIds)
    {
        return sharedQuestionIds.ToDictionary(id => id, id => answers.TryGetValue(id, out var value) ? (double)value : 0.0);
    }

    public static double ComputeSimilarityScore(
        IReadOnlyCollection<int> sharedQuestionIds,
        IReadOnlyCollection<int> multiChoiceIds,
        IReadOnlyDictionary<int, double> graduateAnswers,
        IReadOnlyCollection<SurveyResponse> responses,
        IReadOnlyDictionary<int, int>? scaleMaxValues = null)
    {
        var weightedSum = 0.0;
        var totalWeight = 0.0;

        foreach (var questionId in sharedQuestionIds)
        {
            var trackAnswers = responses
                .Where(r => r.QuestionId == questionId)
                .Select(r => (double)r.AnswerValue)
                .ToList();

            if (trackAnswers.Count == 0 || !graduateAnswers.ContainsKey(questionId))
                continue;

            var graduateValue = graduateAnswers[questionId];
            var weight = QuestionWeights.GetValueOrDefault(questionId, 1.0);

            double slotSimilarity;

            if (multiChoiceIds.Contains(questionId))
            {
                var mostCommonValue = trackAnswers
                    .GroupBy(v => v)
                    .OrderByDescending(g => g.Count())
                    .First()
                    .Key;

                slotSimilarity = graduateValue == mostCommonValue ? 1.0 : 0.0;
            }
            else
            {
                var average = trackAnswers.Average();
                // Normalise by the question's own range (1..max), so a 1-3 question can reach 0% too.
                var max = scaleMaxValues?.GetValueOrDefault(questionId, DefaultScaleMax) ?? DefaultScaleMax;
                var diff = Math.Abs(graduateValue - average) / ScaleRange(max);
                slotSimilarity = 1.0 - Math.Min(diff, 1.0);
            }

            weightedSum += slotSimilarity * weight;
            totalWeight += weight;
        }

        if (totalWeight == 0)
            return 0;

        return Math.Round((weightedSum / totalWeight) * 100, 1);
    }

    /// <summary>Largest possible gap on a 1..max scale. Never below 1, to avoid dividing by zero.</summary>
    public static double ScaleRange(int maxValue) => Math.Max(maxValue - 1, 1);

    private const double AptitudeWeight = 0.4;
    private const double SimilarityWeight = 0.6;

    /// <summary>
    /// Combined score = 40% aptitude + 60% similarity.
    /// When the track has no usable market data (similarityScore is null), the score is aptitude only,
    /// so a track is not pushed down just because few professionals have answered the survey yet.
    /// </summary>
    public static double ComputeCombinedScore(double aptitudePercentage, double? similarityScore)
    {
        if (similarityScore is null)
        {
            return Math.Round(aptitudePercentage, 1);
        }

        return Math.Round((aptitudePercentage * AptitudeWeight) + (similarityScore.Value * SimilarityWeight), 1);
    }

    /// <summary>Number of distinct users behind a set of survey responses.</summary>
    public static int CountRespondents(IEnumerable<SurveyResponse> responses)
    {
        return responses.Select(r => r.UserId).Distinct().Count();
    }

    /// <summary>True when a track has at least the minimum number of respondents (minimum is never below 1).</summary>
    public static bool HasEnoughMarketData(int respondentCount, int minRespondents)
    {
        return respondentCount >= Math.Max(1, minRespondents);
    }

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
    public static string GenerateSimilarityMessage(double combinedScore, double aptitudePercentage, double? similarityScore, string trackName)
    {
        var aptitudeLevel = aptitudePercentage switch
        {
            >= 80 => "strong natural aptitude",
            >= 50 => "moderate aptitude",
            _ => "low aptitude quiz score"
        };

        if (similarityScore is null)
        {
            return $"Based on your quiz only: you show {aptitudeLevel} for {trackName}. Not enough professionals in this track have answered our survey yet, so we can't compare your work preferences with theirs.";
        }

        var similarityLevel = similarityScore switch
        {
            >= 75 => "highly aligned with",
            >= 50 => "moderately aligned with",
            _ => "somewhat different from"
        };

        return combinedScore switch
        {
            >= 80 => $"Excellent match. You have a {aptitudeLevel} for {trackName} and your preferences are {similarityLevel} professionals already working in this field.",
            >= 65 => $"Good match. You show {aptitudeLevel} for {trackName} and your work preferences are {similarityLevel} those of employed professionals in this track.",
            >= 50 => $"Moderate match. You have {aptitudeLevel} for {trackName}, but your preferences differ somewhat from professionals currently in this field.",
            _ => $"Weak match. Your quiz results and preferences show limited alignment with {trackName} professionals. Consider exploring other recommended tracks."
        };
    }
}
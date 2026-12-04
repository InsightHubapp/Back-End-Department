using InsightHub.Domain.Entities;
using InsightHub.Infrastructure.Services;

namespace InsightHub.Tests;

public class SimilarityScaleTests
{
    private static readonly int[] Q112Only = { 112 };
    private static readonly int[] NoMultiChoice = Array.Empty<int>();

    private static SurveyResponse[] Answers(int value) => new[]
    {
        new SurveyResponse { UserId = "a", QuestionId = 112, AnswerValue = value },
        new SurveyResponse { UserId = "b", QuestionId = 112, AnswerValue = value },
    };

    [Theory]
    [InlineData(5, 4.0)]
    [InlineData(3, 2.0)]
    [InlineData(1, 1.0)] // guard against divide by zero
    public void ScaleRange_is_max_minus_one(int max, double expected)
    {
        Assert.Equal(expected, CareerQuizDecisionEngine.ScaleRange(max));
    }

    [Fact]
    public void Opposite_ends_of_a_1_to_3_question_score_zero_when_max_is_3()
    {
        var graduate = new Dictionary<int, double> { { 112, 1 } };
        var maxValues = new Dictionary<int, int> { { 112, 3 } };

        var score = CareerQuizDecisionEngine.ComputeSimilarityScore(Q112Only, NoMultiChoice, graduate, Answers(3), maxValues);

        Assert.Equal(0.0, score);
    }

    [Fact]
    public void Without_max_values_the_old_1_to_5_range_is_used()
    {
        var graduate = new Dictionary<int, double> { { 112, 1 } };

        // gap 2 on a 1-5 scale = 50% similarity (the old behaviour)
        var score = CareerQuizDecisionEngine.ComputeSimilarityScore(Q112Only, NoMultiChoice, graduate, Answers(3));

        Assert.Equal(50.0, score);
    }
}

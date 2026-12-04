using InsightHub.Infrastructure.Services;

namespace InsightHub.Tests;

public class CombinedScoreTests
{
    [Fact]
    public void With_market_data_uses_40_percent_aptitude_and_60_percent_similarity()
    {
        // 0.4 * 80 + 0.6 * 50 = 62
        Assert.Equal(62.0, CareerQuizDecisionEngine.ComputeCombinedScore(80, 50));
    }

    [Fact]
    public void Without_market_data_uses_aptitude_only()
    {
        Assert.Equal(80.0, CareerQuizDecisionEngine.ComputeCombinedScore(80, null));
    }

    [Fact]
    public void Without_market_data_a_track_is_not_pushed_below_one_with_a_poor_similarity()
    {
        // Before this change a track with no data scored 0.4 * aptitude (here 40), below a weaker track with data.
        var noData = CareerQuizDecisionEngine.ComputeCombinedScore(100, null);
        var withData = CareerQuizDecisionEngine.ComputeCombinedScore(60, 30); // 0.4*60 + 0.6*30 = 42

        Assert.True(noData > withData);
    }

    [Fact]
    public void A_real_similarity_of_zero_is_still_counted()
    {
        // 0 means "completely different", which is different from "no data" (null).
        Assert.Equal(32.0, CareerQuizDecisionEngine.ComputeCombinedScore(80, 0));
    }

    [Fact]
    public void Message_without_market_data_says_it_is_based_on_the_quiz_only()
    {
        var message = CareerQuizDecisionEngine.GenerateSimilarityMessage(80, 80, null, "Backend");

        Assert.StartsWith("Based on your quiz only", message);
        Assert.Contains("Backend", message);
    }

    [Fact]
    public void Message_with_market_data_keeps_the_existing_wording()
    {
        var message = CareerQuizDecisionEngine.GenerateSimilarityMessage(85, 90, 80, "Backend");

        Assert.StartsWith("Excellent match.", message);
    }
}

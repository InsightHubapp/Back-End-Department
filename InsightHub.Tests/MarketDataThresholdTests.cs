using InsightHub.Domain.Entities;
using InsightHub.Infrastructure.Services;

namespace InsightHub.Tests;

public class MarketDataThresholdTests
{
    [Theory]
    [InlineData(0, 20, false)]
    [InlineData(19, 20, false)]  // one below the threshold
    [InlineData(20, 20, true)]   // exactly at the threshold
    [InlineData(250, 20, true)]
    [InlineData(0, 0, false)]    // a minimum below 1 is treated as 1: no data is never "enough"
    [InlineData(1, -5, true)]
    public void HasEnoughMarketData_respects_minimum(int respondents, int minimum, bool expected)
    {
        Assert.Equal(expected, CareerQuizDecisionEngine.HasEnoughMarketData(respondents, minimum));
    }

    [Fact]
    public void CountRespondents_counts_distinct_users_not_answers()
    {
        var responses = new[]
        {
            new SurveyResponse { UserId = "a", QuestionId = 111, AnswerValue = 3 },
            new SurveyResponse { UserId = "a", QuestionId = 112, AnswerValue = 2 },
            new SurveyResponse { UserId = "b", QuestionId = 111, AnswerValue = 4 },
        };

        Assert.Equal(2, CareerQuizDecisionEngine.CountRespondents(responses));
    }

    [Fact]
    public void CountRespondents_is_zero_for_no_responses()
    {
        Assert.Equal(0, CareerQuizDecisionEngine.CountRespondents(Array.Empty<SurveyResponse>()));
    }
}

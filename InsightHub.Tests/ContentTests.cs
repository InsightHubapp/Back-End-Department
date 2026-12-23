using InsightHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace InsightHub.Tests;

/// <summary>Jobs, news, interview questions and the analytics filters.</summary>
[Collection(ApiCollection.Name)]
public class ContentTests(ApiFixture api)
{
    [Theory]
    [InlineData("JobsOffers")]
    [InlineData("News")]
    public async Task Rows_with_the_same_date_appear_on_one_page_only(string list)
    {
        var category = Guid.NewGuid().ToString("N");
        var date = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await api.WithDbAsync(db =>
        {
            for (var i = 0; i < 60; i++)
            {
                var name = $"{category}-{i:D2}";
                if (list == "News")
                    db.NewsArticles.Add(new NewsArticle { Title = name, Url = "https://example.com/" + name, Track = category, PublishedAt = date });
                else
                    db.JobOffers.Add(new JobOffer { Title = name, ExternalId = name, CompanyName = "c", Location = "l", Description = "d", RedirectUrl = "u", Category = category, CreatedDate = date });
            }

            return db.SaveChangesAsync();
        });

        var client = await api.NewClient().RegisterAsync();
        var titles = new List<string?>();
        for (var page = 1; page <= 6; page++)
        {
            var result = (await client.PostAsync($"{list}?page={page}&pageSize=10", new[] { new { categoryName = category } })).MustBe(HttpStatusCode.OK).Json;
            Assert.Equal(60, result.GetProperty("totalCount").GetInt32());
            titles.AddRange(result.GetProperty("data").EnumerateArray().Select(x => x.GetProperty("title").GetString()));
        }

        Assert.Equal(60, titles.Distinct().Count());
    }

    [Theory]
    [InlineData("JobsOffers", "[null]")]
    [InlineData("JobsOffers", "[]")]
    [InlineData("JobsOffers", "null")]
    [InlineData("News", "[null]")]
    [InlineData("News", "[]")]
    [InlineData("News", "null")]
    public async Task Empty_categories_are_refused(string list, string body) =>
        (await (await api.NewClient().RegisterAsync()).PostAsync(list, body)).MustBe(HttpStatusCode.BadRequest);

    [Theory]
    [InlineData("JobsOffers")]
    [InlineData("News")]
    public async Task The_lists_need_a_login(string list) =>
        (await api.NewClient().PostAsync(list, new[] { new { categoryName = "Backend Dev" } })).MustBe(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Interview_answers_are_only_revealed_after_the_submission()
    {
        var (category, questions) = await AddQuestionsAsync();
        var user = await api.NewClient().RegisterAsync();

        var served = (await user.PostAsync("InterviewQuiz/Questions", new { trackName = category })).MustBe(HttpStatusCode.OK);

        // The question without a correct option cannot be graded, so it is not asked.
        Assert.Equal(2, served.Json.GetArrayLength());
        Assert.DoesNotContain("isCorrect", served.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("because", served.Text);

        var result = (await user.PostAsync("InterviewQuiz/Submit", new
        {
            answers = new[]
            {
                new { questionId = questions[0].Id, id = questions[0].Answers.First(a => a.IsCorrect).Id },
                new { questionId = questions[1].Id, id = questions[1].Answers.First(a => !a.IsCorrect).Id }
            }
        })).MustBe(HttpStatusCode.OK).Json;

        Assert.Equal(1, result.GetProperty("result").GetInt32());
        Assert.Equal(2, result.GetProperty("total").GetInt32());
        Assert.Equal(2, result.GetProperty("correctAnswers").GetArrayLength());
    }

    [Fact]
    public async Task Interview_submissions_with_invalid_questions_are_refused()
    {
        var (_, questions) = await AddQuestionsAsync();
        var user = await api.NewClient().RegisterAsync();
        var valid = new { questionId = questions[0].Id, id = questions[0].Answers.First().Id };

        (await user.PostAsync("InterviewQuiz/Submit", new { answers = new[] { valid, new { questionId = int.MaxValue, id = 1 } } })).MustBe(HttpStatusCode.BadRequest);
        (await user.PostAsync("InterviewQuiz/Submit", new { answers = new[] { valid, valid } })).MustBe(HttpStatusCode.BadRequest);
        (await user.PostAsync("InterviewQuiz/Submit", """{ "answers": [null] }""")).MustBe(HttpStatusCode.BadRequest);
        (await user.PostAsync("InterviewQuiz/Submit", """{ "answers": null }""")).MustBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("""{ "filters": { "salary_avg": { ">=": 5000, "<=": 1000 } } }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "filters": { "salary_avg": { ">=": -1 } } }""", HttpStatusCode.BadRequest)]
    [InlineData("""{ "filters": null }""", HttpStatusCode.BadRequest)]
    // Valid filters reach the analytics service, which is not running here.
    [InlineData("""{ "filters": { "salary_avg": { ">=": 5000 } } }""", HttpStatusCode.BadGateway)]
    [InlineData("""{ "filters": { "salary_avg": { ">=": 1000, "<=": 5000 } } }""", HttpStatusCode.BadGateway)]
    public async Task Explore_checks_the_salary_filter(string body, HttpStatusCode expected)
    {
        var user = await api.NewClient().RegisterAsync();

        (await user.PostAsync("AnalysisProxy/explore", body)).MustBe(expected);
    }

    private async Task<(string Category, List<InterviewQuestion> Questions)> AddQuestionsAsync()
    {
        var category = Guid.NewGuid().ToString("N");
        List<InterviewQoption> Options(bool withCorrect) =>
            [new() { Option = "a", Number = 1, IsCorrect = withCorrect }, new() { Option = "b", Number = 2 }];

        var questions = Enumerable.Range(0, 3).Select(i => new InterviewQuestion
        {
            ExternalId = $"{category}-{i}",
            Question = $"Question {i}",
            Type = "MULTIPLE_CHOICE",
            Explanation = "because",
            Category = category,
            Answers = Options(withCorrect: i < 2)
        }).ToList();

        await api.WithDbAsync(db =>
        {
            db.InterviewQuestions.AddRange(questions);
            return db.SaveChangesAsync();
        });
        return (category, questions);
    }
}

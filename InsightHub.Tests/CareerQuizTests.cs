using InsightHub.Domain.Entities;
using InsightHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text.Json;

namespace InsightHub.Tests;

[Collection(ApiCollection.Name)]
public class CareerQuizTests(ApiFixture api)
{
    private const int EmbeddedTrack = 7;
    private static readonly int[] Tracks = Enumerable.Range(2, 9).ToArray();

    [Fact]
    public async Task The_survey_needs_every_answer_once()
    {
        var user = await api.NewClient().RegisterAsync(trackId: 2);

        (await user.PostAsync("Survey/submit", Answers.Body(Enumerable.Range(101, 19), _ => 3))).MustBe(HttpStatusCode.BadRequest);
        (await user.PostAsync("Survey/submit", Answers.Survey(value: 99))).MustBe(HttpStatusCode.BadRequest);
        (await user.PostAsync("Survey/submit", Answers.Survey())).MustBe(HttpStatusCode.OK);
        (await user.PostAsync("Survey/submit", Answers.Survey())).MustBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task The_questions_come_in_three_parts_and_do_not_show_their_track()
    {
        var user = await api.NewClient().RegisterAsync();

        var questions = (await user.GetAsync("CareerQuiz/questions")).MustBe(HttpStatusCode.OK).Json.EnumerateArray().ToList();

        var ids = questions.Select(q => q.GetProperty("id").GetInt32()).ToList();
        Assert.Equal(Enumerable.Range(201, 27), ids.Take(27).Order());
        Assert.Equal(Enumerable.Range(228, 6), ids.Skip(27).Take(6).Order());
        Assert.Equal(Enumerable.Range(234, 12), ids.Skip(33).Order());
        Assert.All(questions, q => Assert.Equal("Choice", q.GetProperty("type").GetString()));
        Assert.All(questions, q => Assert.DoesNotContain("trackId", q.GetRawText()));
        Assert.All(questions.Take(27).Concat(questions.Skip(33)), q =>
            Assert.Equal([1, 2, 3, 4, 5], q.GetProperty("options").EnumerateArray().Select(o => o.GetProperty("numericValue").GetInt32())));
        Assert.All(questions.Skip(27).Take(6), q =>
            Assert.Equal([1, 2, 3], q.GetProperty("options").EnumerateArray().Select(o => o.GetProperty("numericValue").GetInt32()).Order()));
    }

    [Fact]
    public async Task The_quiz_refuses_incomplete_and_invalid_answers()
    {
        var user = await api.NewClient().RegisterAsync();

        foreach (var answers in new object[]
        {
            Answers.Body(Enumerable.Range(201, 44), _ => 3),
            Answers.Body(Enumerable.Range(201, 44).Append(201), _ => 3),
            Answers.Quiz(_ => 0),
            Answers.Quiz(_ => 6),
            Answers.Quiz(_ => 3, _ => 4),
            """{ "answers": [null] }""",
            """{ "answers": [] }"""
        })
        {
            (await user.PostAsync("CareerQuiz/full-match", answers)).MustBe(HttpStatusCode.BadRequest);
        }

        (await user.GetAsync("CareerQuiz/result")).MustBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Answers_to_the_old_quiz_are_refused_with_a_reason()
    {
        var user = await api.NewClient().RegisterAsync();

        var result = (await user.PostAsync("CareerQuiz/full-match", Answers.Body(Enumerable.Range(111, 50), _ => 1)))
            .MustBe(HttpStatusCode.BadRequest);

        Assert.Equal("The quiz has changed. Please start it again.", result.Json.GetProperty("message").GetString());
    }

    [Fact]
    public async Task No_track_is_recommended_to_a_person_who_dislikes_everything()
    {
        var user = await api.NewClient().RegisterAsync();

        var result = (await user.PostAsync("CareerQuiz/full-match", Answers.Quiz(_ => 1))).MustBe(HttpStatusCode.OK);

        Assert.Equal(0, result.Json.GetProperty("topTracks").GetArrayLength());
        Assert.Contains("No track", result.Json.GetProperty("message").GetString());
    }

    [Fact]
    public async Task The_result_explains_itself_and_is_stored_unchanged()
    {
        var user = await api.NewClient().RegisterAsync();

        var submitted = (await user.PostAsync("CareerQuiz/full-match", Answers.Quiz(EmbeddedTrack))).MustBe(HttpStatusCode.OK);
        var stored = (await user.GetAsync("CareerQuiz/result")).MustBe(HttpStatusCode.OK);

        Assert.Equal("Clear", submitted.Json.GetProperty("clarity").GetString());
        Assert.Contains("Embedded", submitted.Json.GetProperty("message").GetString());
        var track = Assert.Single(submitted.Json.GetProperty("topTracks").EnumerateArray());
        Assert.Equal(15, track.GetProperty("track").GetProperty("score").GetInt32());
        Assert.Equal(100, track.GetProperty("track").GetProperty("percentage").GetDouble());
        var reasons = track.GetProperty("reasons").EnumerateArray().Select(r => r.GetString()!).ToList();
        Assert.NotEmpty(reasons);
        // Installed app versions only show this text.
        Assert.Equal(string.Join(" ", reasons), track.GetProperty("similarityMessage").GetString());

        foreach (var property in new[] { "topTracks", "message", "clarity" })
            Assert.Equal(submitted.Json.GetProperty(property).GetRawText(), stored.Json.GetProperty(property).GetRawText());
    }

    [Fact]
    public async Task Equal_tracks_are_reported_as_close_and_keep_their_order()
    {
        var user = await api.NewClient().RegisterAsync();

        var submitted = (await user.PostAsync("CareerQuiz/full-match", Answers.Quiz(_ => 4))).MustBe(HttpStatusCode.OK);
        var stored = (await user.GetAsync("CareerQuiz/result")).MustBe(HttpStatusCode.OK);

        Assert.Equal("Close", submitted.Json.GetProperty("clarity").GetString());
        Assert.Contains("do not clearly separate", submitted.Json.GetProperty("message").GetString());
        Assert.Equal(3, TrackIds(submitted).Length);
        Assert.Equal(TrackIds(submitted), TrackIds(stored));
    }

    [Fact]
    public async Task Taking_the_quiz_again_replaces_the_old_answers_and_result()
    {
        var user = await api.NewClient().RegisterAsync();
        var userId = await api.WithDbAsync(async db =>
        {
            // The state after the update: an answer and a result from the old quiz.
            var id = await db.Users.Where(u => u.Email == user.Email).Select(u => u.Id).SingleAsync();
            db.SurveyResponses.Add(new SurveyResponse { UserId = id, QuestionId = 118, AnswerValue = 1 });
            db.QuizResults.Add(new QuizResult
            {
                UserId = id,
                CreatedAt = DateTime.UtcNow,
                Tracks = [new QuizResultTrack { TrackId = 2, TrackName = "Backend Dev", SimilarityMessage = "Good match." }]
            });
            await db.SaveChangesAsync();
            return id;
        });
        var old = (await user.GetAsync("CareerQuiz/result")).MustBe(HttpStatusCode.OK);
        Assert.Equal("Top recommendation: Backend Dev.", old.Json.GetProperty("message").GetString());

        (await user.PostAsync("CareerQuiz/full-match", Answers.Quiz(likedTrack: 3))).MustBe(HttpStatusCode.OK);
        (await user.PostAsync("CareerQuiz/full-match", Answers.Quiz(EmbeddedTrack))).MustBe(HttpStatusCode.OK);

        Assert.Equal(new[] { EmbeddedTrack }, TrackIds((await user.GetAsync("CareerQuiz/result")).MustBe(HttpStatusCode.OK)));
        var answers = await api.WithDbAsync(db => db.SurveyResponses.Where(r => r.UserId == userId).Select(r => r.QuestionId).ToListAsync());
        Assert.Equal(Enumerable.Range(201, 45), answers.Order());
    }

    [Fact]
    public async Task Market_data_is_shown_for_five_employees_who_answered()
    {
        await SetEmployeesAsync(_ => 5);

        var insights = (await GetEmbeddedAsync()).GetProperty("marketInsights");

        Assert.Equal(5, insights.GetProperty("totalEmployeesInTrack").GetInt32());
        Assert.Equal(3, insights.GetProperty("avgSalarySatisfaction").GetDouble());
    }

    [Fact]
    public async Task Market_data_does_not_change_the_recommendation()
    {
        await SetEmployeesAsync(_ => 0);
        var without = await GetEmbeddedAsync();
        await SetEmployeesAsync(track => track == EmbeddedTrack ? 5 : 9);
        var with = await GetEmbeddedAsync();

        foreach (var property in new[] { "combinedScore", "trackSimilarityScore", "similarityMessage" })
            Assert.Equal(without.GetProperty(property).GetRawText(), with.GetProperty(property).GetRawText());
    }

    [Fact]
    public async Task Market_data_of_a_few_employees_is_hidden()
    {
        // The fifth employee has not answered, so an average would still be about only four people.
        await SetEmployeesAsync(track => track == EmbeddedTrack ? 4 : 5);
        await api.WithDbAsync(db =>
        {
            db.Users.Add(NewEmployee(EmbeddedTrack));
            return db.SaveChangesAsync();
        });

        var insights = (await GetEmbeddedAsync()).GetProperty("marketInsights");

        Assert.Equal(0, insights.GetProperty("totalEmployeesInTrack").GetInt32());
        Assert.Equal(0, insights.GetProperty("avgSalarySatisfaction").GetDouble());
        Assert.Equal(0, insights.GetProperty("avgYearsExperience").GetDouble());
        Assert.Equal("N/A", insights.GetProperty("mostCommonEnvironment").GetString());
    }

    private static int[] TrackIds(ApiResponse result) => result.Json.GetProperty("topTracks").EnumerateArray()
        .Select(t => t.GetProperty("track").GetProperty("trackId").GetInt32()).ToArray();

    /// <summary>The recommendation for a new user who only likes the Embedded track.</summary>
    private async Task<JsonElement> GetEmbeddedAsync()
    {
        var user = await api.NewClient().RegisterAsync();
        var result = (await user.PostAsync("CareerQuiz/full-match", Answers.Quiz(EmbeddedTrack))).MustBe(HttpStatusCode.OK);
        return Assert.Single(result.Json.GetProperty("topTracks").EnumerateArray());
    }

    private static ApplicationUser NewEmployee(int trackId) => new()
    {
        UserName = ApiClient.NewEmail(),
        FirstName = "Market",
        LastName = "Employee",
        IsEmployed = true,
        TrackId = trackId,
        YearsExperience = 4
    };

    private Task SetEmployeesAsync(Func<int, int> countPerTrack) => api.WithDbAsync(async db =>
    {
        await db.Users.Where(u => u.IsEmployed).ExecuteDeleteAsync();
        foreach (var trackId in Tracks)
        {
            for (var i = 0; i < countPerTrack(trackId); i++)
            {
                var employee = NewEmployee(trackId);
                employee.SurveyResponses = Enumerable.Range(101, 20)
                    .Select(id => new SurveyResponse { QuestionId = id, AnswerValue = 3 }).ToList();
                db.Users.Add(employee);
            }
        }

        await db.SaveChangesAsync();
    });
}

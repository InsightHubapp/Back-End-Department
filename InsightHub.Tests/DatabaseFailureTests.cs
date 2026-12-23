using System.Net;

namespace InsightHub.Tests;

/// <summary>A database failure is not the user's mistake, and its text is not for the user.</summary>
[Collection(ApiCollection.Name)]
public class DatabaseFailureTests(ApiFixture api)
{
    [Fact]
    public async Task Registration()
    {
        var client = api.NewClient();
        var token = await client.VerifyEmailAsync(client.Email);

        await MustFailGenericallyAsync("AspNetUsers", () =>
            client.PostAsync("Account/register", client.Registration(client.Email, token)));
    }

    [Fact]
    public async Task Password_reset()
    {
        var client = api.NewClient();
        var verificationToken = await client.VerifyEmailAsync(client.Email);

        await MustFailGenericallyAsync("AspNetUsers", () => client.PostAsync("Account/reset-password", new
        {
            email = client.Email,
            verificationToken,
            newPassword = ApiClient.Password,
            confirmPassword = ApiClient.Password
        }));
    }

    [Fact]
    public async Task Survey_questions()
    {
        var user = await api.NewClient().RegisterAsync(trackId: 2);

        await MustFailGenericallyAsync("Questions", () => user.GetAsync("Survey/questions"));
    }

    [Fact]
    public async Task Career_quiz()
    {
        var user = await api.NewClient().RegisterAsync();

        await MustFailGenericallyAsync("Tracks", () => user.PostAsync("CareerQuiz/full-match", Answers.Quiz(likedTrack: 3)));
    }

    [Fact]
    public async Task Interview_answers()
    {
        var user = await api.NewClient().RegisterAsync();

        await MustFailGenericallyAsync("InterviewQuestions", () =>
            user.PostAsync("InterviewQuiz/Submit", new { answers = new[] { new { questionId = 1, id = 1 } } }));
    }

    private async Task MustFailGenericallyAsync(string table, Func<Task<ApiResponse>> request)
    {
        api.FailingTable.Name = table;
        try
        {
            var response = (await request()).MustBe(HttpStatusCode.InternalServerError);
            Assert.DoesNotContain(FailingTable.InternalText, response.Text);
        }
        finally
        {
            api.FailingTable.Name = null;
        }
    }
}

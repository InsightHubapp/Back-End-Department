using Microsoft.EntityFrameworkCore;
using System.Net;

namespace InsightHub.Tests;

[Collection(ApiCollection.Name)]
public class AccountTests(ApiFixture api)
{
    private const int BackendTrack = 2;

    [Fact]
    public async Task A_registered_user_can_sign_in_and_read_the_profile()
    {
        var user = await api.NewClient().RegisterAsync();
        user.UseToken((await user.LoginAsync()).MustBe(HttpStatusCode.OK));

        var profile = (await user.GetAsync("Account/profile")).MustBe(HttpStatusCode.OK).Json;

        Assert.Equal(user.Email, profile.GetProperty("email").GetString());
        Assert.Equal("2000-05-10", profile.GetProperty("birthDate").GetString());
    }

    [Fact]
    public async Task Registration_needs_the_token_of_the_same_email()
    {
        var client = api.NewClient();
        var token = await client.VerifyEmailAsync(ApiClient.NewEmail());

        (await client.PostAsync("Account/register", client.Registration(ApiClient.NewEmail(), token)))
            .MustBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task An_email_with_an_apostrophe_can_register_sign_in_and_reset_the_password()
    {
        var user = await api.NewClient().RegisterAsync(email: ApiClient.NewEmail("o'brien"));
        (await user.LoginAsync()).MustBe(HttpStatusCode.OK);

        (await user.PostAsync("Account/reset-password", new
        {
            email = user.Email,
            verificationToken = await user.VerifyEmailAsync(user.Email),
            newPassword = "NewPassw0rd",
            confirmPassword = "NewPassw0rd"
        })).MustBe(HttpStatusCode.OK);

        (await user.LoginAsync("NewPassw0rd")).MustBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var user = await api.NewClient().RegisterAsync();
        (await user.PostAsync("Account/logout")).MustBe(HttpStatusCode.OK);

        (await user.GetAsync("Account/profile")).MustBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        var user = await api.NewClient().RegisterAsync();
        for (var i = 0; i < 5; i++)
            (await user.LoginAsync("Wrong1")).MustBe(HttpStatusCode.Unauthorized);

        (await user.LoginAsync()).MustBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_failed_mail_is_reported_and_does_not_use_up_the_requests()
    {
        var client = api.NewClient();
        api.Mail.IsDown = true;
        try
        {
            for (var i = 0; i < 4; i++)
                (await client.PostAsync("Account/send-otp", new { email = client.Email }))
                    .MustBe(HttpStatusCode.ServiceUnavailable);
        }
        finally
        {
            api.Mail.IsDown = false;
        }

        (await client.PostAsync("Account/send-otp", new { email = client.Email })).MustBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Fields_that_are_not_sent_stay_unchanged()
    {
        var user = await api.NewClient().RegisterAsync();

        var profile = (await user.PutAsync("Account/UpdateProfile", new { firstName = "New" }))
            .MustBe(HttpStatusCode.OK).Json;

        Assert.Equal("New", profile.GetProperty("firstName").GetString());
        Assert.Equal("User", profile.GetProperty("lastName").GetString());
        Assert.Equal("2000-05-10", profile.GetProperty("birthDate").GetString());
    }

    [Theory]
    [InlineData("""{ "birthDate": "not a date" }""")]
    [InlineData("""{ "firstName": "   " }""")]
    [InlineData("""{ "yearsExperience": 999 }""")]
    [InlineData("""{ "isEmployed": true, "trackName": "No such track" }""")]
    [InlineData("{ not json")]
    [InlineData("")]
    public async Task A_refused_update_says_why_in_one_format(string body)
    {
        var user = await api.NewClient().RegisterAsync();

        var response = (await user.PutAsync("Account/UpdateProfile", body)).MustBe(HttpStatusCode.BadRequest);

        Assert.DoesNotContain("System.", response.Text);
        Assert.All(response.Json.GetProperty("errors").EnumerateArray(),
            error => Assert.False(string.IsNullOrWhiteSpace(error.GetString())));
    }

    [Theory]
    [InlineData("GET", "Account/profile", HttpStatusCode.Unauthorized)]
    [InlineData("GET", "NoSuchRoute", HttpStatusCode.NotFound)]
    [InlineData("GET", "Account/login", HttpStatusCode.MethodNotAllowed)]
    [InlineData("POST", "Account/login", HttpStatusCode.UnsupportedMediaType)]
    public async Task Errors_from_outside_the_controllers_have_a_message_too(
        string method, string path, HttpStatusCode expected) =>
        (await api.NewClient().SendAsync(new HttpMethod(method), path)).MustBe(expected);

    [Fact]
    public async Task The_email_check_answers_in_the_common_format()
    {
        var user = await api.NewClient().RegisterAsync();

        (await user.PostAsync("Account/EmailExistance", new { email = ApiClient.NewEmail() })).MustBe(HttpStatusCode.NotFound);
        Assert.NotNull((await user.PostAsync("Account/EmailExistance", new { email = user.Email })).MustBe(HttpStatusCode.OK).Message);
    }

    [Theory]
    [InlineData("""{ "isEmployed": true, "trackName": "Backend Dev", "firstName": "Same" }""", 20, true)]
    [InlineData("""{ "isEmployed": true, "trackName": "Frontend Dev" }""", 0, false)]
    [InlineData("""{ "isEmployed": false, "trackName": "" }""", 0, false)]
    public async Task Survey_answers_belong_to_one_track(string update, int answersLeft, bool completed)
    {
        var user = await api.NewClient().RegisterAsync(BackendTrack);
        (await user.PostAsync("Survey/submit", Answers.Survey())).MustBe(HttpStatusCode.OK);

        (await user.PutAsync("Account/UpdateProfile", update)).MustBe(HttpStatusCode.OK);

        Assert.Equal(answersLeft, await CountAnswersAsync(user));
        Assert.Equal(completed, await HasCompletedAssessmentAsync(user));
    }

    [Fact]
    public async Task A_quiz_result_ends_when_the_user_gets_a_job()
    {
        var user = await api.NewClient().RegisterAsync();
        (await user.PostAsync("CareerQuiz/full-match", Answers.Quiz(likedTrack: 3))).MustBe(HttpStatusCode.OK);

        (await user.PutAsync("Account/UpdateProfile", new { isEmployed = false, trackName = "Backend Dev" }))
            .MustBe(HttpStatusCode.OK);
        (await user.GetAsync("CareerQuiz/result")).MustBe(HttpStatusCode.OK);

        (await user.PutAsync("Account/UpdateProfile", new { isEmployed = true, trackName = "Backend Dev" }))
            .MustBe(HttpStatusCode.OK);
        (await user.GetAsync("CareerQuiz/result")).MustBe(HttpStatusCode.NotFound);
        Assert.Equal(0, await CountAnswersAsync(user));
    }

    private Task<int> CountAnswersAsync(ApiClient user) => api.WithDbAsync(db =>
        db.SurveyResponses.CountAsync(r => db.Users.Any(u => u.Id == r.UserId && u.Email == user.Email)));

    private static async Task<bool> HasCompletedAssessmentAsync(ApiClient user) =>
        (await user.GetAsync("UserSubmission/EmploymentStatus")).MustBe(HttpStatusCode.OK)
            .Json.GetProperty("hasCompletedAssessment").GetBoolean();
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace InsightHub.Tests;

public record ApiResponse(HttpStatusCode Status, string Text)
{
    public JsonElement Json => JsonDocument.Parse(Text).RootElement;
    public string? Message => Json.GetProperty("message").GetString();

    /// <summary>Every refused request must tell the user why, in the field that the mobile app reads.</summary>
    public ApiResponse MustBe(HttpStatusCode expected)
    {
        Assert.True(Status == expected, $"Expected {expected}, got {Status}: {Text}");
        if ((int)expected >= 400)
            Assert.False(string.IsNullOrWhiteSpace(Message));
        return this;
    }
}

public class ApiClient(HttpClient http, FakeEmailSender mail)
{
    public const string Password = "Passw0rd";

    public string Email { get; private set; } = NewEmail();

    public static string NewEmail(string localPart = "user") => $"{localPart}{Guid.NewGuid():N}@example.com";

    public async Task<ApiResponse> SendAsync(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, "/api/" + path);
        if (body != null)
            request.Content = body is string json
                ? new StringContent(json, new MediaTypeHeaderValue("application/json"))
                : JsonContent.Create(body);

        using var response = await http.SendAsync(request);
        return new ApiResponse(response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    public Task<ApiResponse> GetAsync(string path) => SendAsync(HttpMethod.Get, path);
    public Task<ApiResponse> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);
    public Task<ApiResponse> PutAsync(string path, object body) => SendAsync(HttpMethod.Put, path, body);

    public async Task<string> VerifyEmailAsync(string email)
    {
        (await PostAsync("Account/send-otp", new { email })).MustBe(HttpStatusCode.OK);
        var otp = string.Concat(Regex.Matches(mail.LastBodyTo(email), @">(\d)</td>").Select(m => m.Groups[1].Value));
        var response = await PostAsync("Account/verify-otp", new { email, otp });
        return response.MustBe(HttpStatusCode.OK).Json.GetProperty("verificationToken").GetString()!;
    }

    public object Registration(string email, string verificationToken, int? trackId = null) => new
    {
        firstName = "Test",
        lastName = "User",
        email,
        gender = 1,
        birthDate = "2000-05-10",
        isEmployed = trackId != null,
        trackId,
        yearsExperience = 3,
        password = Password,
        confirmPassword = Password,
        verificationToken
    };

    /// <summary>Registers and signs in. A user with a track is employed.</summary>
    public async Task<ApiClient> RegisterAsync(int? trackId = null, string? email = null)
    {
        Email = email ?? Email;
        var response = await PostAsync(
            "Account/register", Registration(Email, await VerifyEmailAsync(Email), trackId));
        UseToken(response.MustBe(HttpStatusCode.OK));
        return this;
    }

    public Task<ApiResponse> LoginAsync(string password = Password) =>
        PostAsync("Account/login", new { email = Email, password });

    public void UseToken(ApiResponse response) =>
        http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", response.Json.GetProperty("token").GetString());
}

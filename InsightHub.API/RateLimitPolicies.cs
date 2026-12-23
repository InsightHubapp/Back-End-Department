using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using System.Threading.RateLimiting;
namespace InsightHub
{
    public static class RateLimitPolicies
    {
        public const string CareerQuiz = "CareerQuizPolicy";
        public const string Account = "AccountPolicy";

        // Always by IP: a bearer token must not buy extra login or OTP attempts.
        public const string Anonymous = "AnonymousPolicy";
        public const string EmailCheck = "EmailCheckPolicy";
        public const string PublicLists = "PublicListsPolicy";

        private static string Ip(HttpContext context) =>
            context.Connection.RemoteIpAddress?.ToString() ?? "anonymous";

        private static string UserOrIp(HttpContext context) =>
            context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? Ip(context);

        private static RateLimitPartition<string> PerMinute(string key, int limit) =>
            RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });

        public static void Register(RateLimiterOptions options)
        {
            options.AddPolicy(CareerQuiz, context => PerMinute(UserOrIp(context), 10));
            options.AddPolicy(Account, context => PerMinute(UserOrIp(context), 10));
            options.AddPolicy(Anonymous, context => PerMinute(Ip(context), 10));
            options.AddPolicy(EmailCheck, context => PerMinute(Ip(context), 10));
            options.AddPolicy(PublicLists, context => PerMinute(Ip(context), 60));

            options.OnRejected = async (context, token) =>
            {
                context.HttpContext.Response.StatusCode = 429;
                await context.HttpContext.Response.WriteAsJsonAsync(new
                {
                    message = "Too many requests. Please try again later."
                });
            };
        }
    }
}




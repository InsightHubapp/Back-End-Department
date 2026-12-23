using Hangfire.Dashboard;

namespace InsightHub;

/// <summary>
/// Allows the Hangfire dashboard only for requests made directly on this machine.
/// A tunnel or reverse proxy (such as ngrok) also connects from this machine, so forwarded requests are refused.
/// </summary>
public class DirectLocalDashboardFilter : IDashboardAuthorizationFilter
{
    private static readonly LocalRequestsOnlyAuthorizationFilter LocalOnly = new();

    public bool Authorize(DashboardContext context)
    {
        // UseForwardedHeaders replaces X-Forwarded-For with X-Original-For.
        var headers = context.GetHttpContext().Request.Headers;
        return LocalOnly.Authorize(context)
            && !headers.ContainsKey("X-Forwarded-For")
            && !headers.ContainsKey("X-Original-For");
    }
}

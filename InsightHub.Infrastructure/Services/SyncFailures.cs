using System.Net;

namespace InsightHub.Infrastructure.Services;

/// <summary>
/// Collects the failed requests of one sync. The sync goes on and keeps what it gets, then throws at the end so that
/// Hangfire shows the job as failed and tries it again.
/// </summary>
public sealed class SyncFailures
{
    private const int MaxInARow = 3;
    private readonly List<string> _failures = new();
    private int _inARow;

    /// <summary>True when the key was refused or several requests in a row failed, so more requests are pointless.</summary>
    public bool ShouldStop { get; private set; }

    public void Succeeded() => _inARow = 0;

    /// <summary>Only the message is kept. It must not contain the request URL, because that holds the API key.</summary>
    public void Add(string request, Exception ex)
    {
        _failures.Add($"{request}: {ex.Message}");
        _inARow++;
        ShouldStop = _inARow >= MaxInARow
            || ex is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden };
    }

    public void ThrowIfAny()
    {
        if (_failures.Count > 0)
            throw new InvalidOperationException(
                $"{_failures.Count} request(s) failed. The rest was saved. {string.Join(" | ", _failures)}");
    }
}

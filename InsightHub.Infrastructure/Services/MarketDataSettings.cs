namespace InsightHub.Infrastructure.Services;

/// <summary>
/// Settings for comparing graduates with employed professionals (the "MarketData" config section).
/// </summary>
public class MarketDataSettings
{
    public const string SectionName = "MarketData";

    /// <summary>
    /// Minimum number of employed users in a track who answered the shared questions (111-120)
    /// before similarity and market insights are shown for that track. Values below 1 are treated as 1.
    /// </summary>
    public int MinResponsesPerTrack { get; set; } = 20;
}

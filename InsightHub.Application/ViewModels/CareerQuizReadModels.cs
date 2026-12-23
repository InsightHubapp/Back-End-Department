namespace InsightHub.Application.ViewModels;

public class CareerQuizQuestionViewModel
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public List<CareerQuizQuestionOptionViewModel> Options { get; set; } = new();
}

public class CareerQuizQuestionOptionViewModel
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public int NumericValue { get; set; }
}

public class CareerQuizStoredResultViewModel
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Message { get; set; } = string.Empty;

    /// <summary>"Clear", "Moderate" or "Close". Empty for results of the old quiz.</summary>
    public string Clarity { get; set; } = string.Empty;
    public List<CareerQuizStoredTrackViewModel> TopTracks { get; set; } = new();
}

public class CareerQuizStoredTrackViewModel
{
    public CareerQuizStoredTrackInfoViewModel Track { get; set; } = new();

    /// <summary>How well the work style fits the track, 0 to 100.</summary>
    public double TrackSimilarityScore { get; set; }

    /// <summary>The reasons as one text, for app versions that do not know <see cref="Reasons"/>.</summary>
    public string SimilarityMessage { get; set; } = string.Empty;

    public List<string> Reasons { get; set; } = new();
    public string WatchOut { get; set; } = string.Empty;
    public double CombinedScore { get; set; }
    public CareerQuizStoredMarketInsightsViewModel MarketInsights { get; set; } = new();
}

public class CareerQuizStoredTrackInfoViewModel
{
    public int? TrackId { get; set; }
    public string TrackName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string RequiredSkills { get; set; } = string.Empty;
    public int Score { get; set; }
    public int MaxScore { get; set; }
    public double Percentage { get; set; }
    public double CombinedScore { get; set; }
}

public class CareerQuizStoredMarketInsightsViewModel
{
    /// <summary>0 when too few employees answered. The other values are then empty too.</summary>
    public int TotalEmployeesInTrack { get; set; }
    public double AvgTechnicalLevel { get; set; }
    public double AvgSoftSkills { get; set; }
    public double AvgSalarySatisfaction { get; set; }
    public double AvgWorkLifeBalance { get; set; }
    public string MostCommonEnvironment { get; set; } = string.Empty;
    public string MostCommonCompanySize { get; set; } = string.Empty;
    public double AvgYearsExperience { get; set; }
    public double AvgConsistency { get; set; }
    public double AvgAdaptability { get; set; }
    public double AvgTeamwork { get; set; }
    public double AvgProblemSolving { get; set; }
    public double AvgLearningProactivity { get; set; }
    public double AvgCommunication { get; set; }
    public double AvgPrioritization { get; set; }
    public double AvgOwnership { get; set; }
    public double AvgCollaboration { get; set; }
    public double AvgResilience { get; set; }
}

namespace InsightHub.Infrastructure.Services;

/// <summary>How clearly the answers point to the first track.</summary>
public static class QuizClarity
{
    public const string Clear = "Clear";
    public const string Moderate = "Moderate";
    public const string Close = "Close";
}

/// <param name="InterestPoints">The three interest answers of the track, 3 to 15.</param>
/// <param name="WorkStyle">How well the work style fits, 0 to 100. 50 is neutral.</param>
/// <param name="Score">The total that decides the order, 0 to 100.</param>
/// <param name="WatchOut">Empty when nothing in the answers speaks against the track.</param>
public record TrackScore(
    int TrackId, int InterestPoints, double WorkStyle, double Score, IReadOnlyList<string> Reasons, string WatchOut);

/// <param name="Tracks">The best tracks, at most three. Empty when the person liked none of them.</param>
public record QuizOutcome(IReadOnlyList<TrackScore> Tracks, string Clarity);

/// <summary>Turns a complete set of valid answers into recommendations.</summary>
public static class CareerQuizScorer
{
    public const int MaximumInterestPoints = InterestsPerTrack * 5;

    private const double InterestWeight = 0.60;
    private const double ScenarioWeight = 0.25;
    private const double WorkStyleWeight = 0.15;

    private const int InterestsPerTrack = 3;
    private const double ScenariosPerTrack = 2;
    private const int MaximumTracks = 3;

    /// <summary>"Dislike" for every activity of a track.</summary>
    private const int DislikedPoints = InterestsPerTrack * 2;

    /// <summary>"Like" for every activity of a track.</summary>
    private const int LikedPoints = InterestsPerTrack * 4;

    /// <summary>Tracks whose interest points differ by no more than this were answered practically the same.</summary>
    private const int FlatRange = 2;

    /// <summary>The lead of the first track, in points of the score. Checked with simulated answers.</summary>
    private const double ClearLead = 15;
    private const double CloseLead = 6;

    /// <summary>From this strength on, a trait (-1 to 1) is worth mentioning.</summary>
    private const double StrongTrait = 0.5;

    public static QuizOutcome Score(IReadOnlyDictionary<int, int> answers)
    {
        var points = CareerQuizCatalog.Interests
            .GroupBy(q => q.TrackId)
            .ToDictionary(g => g.Key, g => g.Sum(q => answers[q.Id]));
        var total = points.Values.Sum();
        var isFlat = points.Values.Max() - points.Values.Min() <= FlatRange;

        var ranked = points.Keys
            .Select(trackId => new
            {
                TrackId = trackId,
                WorkStyle = WorkStyleFit(answers, trackId),
                Score = Math.Round(100 * InterestWeight * RelativeInterest(points, trackId)
                    + 100 * ScenarioWeight * ScenarioShare(answers, trackId)
                    + WorkStyleWeight * WorkStyleFit(answers, trackId), 1)
            })
            .OrderByDescending(t => t.Score)
            .ThenByDescending(t => t.WorkStyle)
            .ThenBy(t => t.TrackId)
            .ToList();

        // Being below the average says nothing about a track that was liked, or among practically equal tracks.
        var recommended = ranked
            .Where(t => points[t.TrackId] > DislikedPoints && (isFlat || points[t.TrackId] >= LikedPoints || points[t.TrackId] * points.Count >= total))
            .Take(MaximumTracks)
            .ToList();
        if (recommended.Count == 0)
            return new QuizOutcome([], QuizClarity.Close);

        var first = recommended[0];
        var lead = first.Score - ranked.Where(t => t.TrackId != first.TrackId).Max(t => t.Score);

        return new QuizOutcome(
            recommended
                .Select(t => new TrackScore(
                    t.TrackId, points[t.TrackId], t.WorkStyle, t.Score, Reasons(answers, t.TrackId, isFlat), WatchOut(answers, t.TrackId)))
                .ToList(),
            isFlat || lead < CloseLead ? QuizClarity.Close
                : lead >= ClearLead ? QuizClarity.Clear
                : QuizClarity.Moderate);
    }

    /// <summary>0 to 100. A person without a strong trait, or who gives every statement the same answer, gets 50.</summary>
    public static double WorkStyleFit(IReadOnlyDictionary<int, int> answers, int trackId)
    {
        var needs = CareerQuizCatalog.TraitNeeds[trackId];
        var fit = needs.Sum(n => n.Weight * Trait(answers, n.Trait)) / needs.Sum(n => Math.Abs(n.Weight));
        return Math.Round(50 + 50 * fit, 1);
    }

    /// <summary>
    /// 0 to 1, compared with the person's own average. Some people like everything and some are strict, and only the
    /// differences between the tracks say something. A difference below one step of the scale stays small.
    /// </summary>
    private static double RelativeInterest(Dictionary<int, int> points, int trackId)
    {
        var average = points.Values.Average();
        var largestDifference = points.Values.Max(p => Math.Abs(p - average));
        return 0.5 + (points[trackId] - average) / (2 * Math.Max(largestDifference, InterestsPerTrack));
    }

    private static IEnumerable<QuizChoice> ChosenActivities(IReadOnlyDictionary<int, int> answers, int trackId) =>
        CareerQuizCatalog.Scenarios.SelectMany(q => q.Choices.Where(c => c.TrackId == trackId && c.Value == answers[q.Id]));

    private static double ScenarioShare(IReadOnlyDictionary<int, int> answers, int trackId) =>
        ChosenActivities(answers, trackId).Count() / ScenariosPerTrack;

    /// <summary>-1 to 1. The reversed statement counts the other way round.</summary>
    private static double Trait(IReadOnlyDictionary<int, int> answers, WorkTrait trait) =>
        CareerQuizCatalog.WorkStyle
            .Where(q => q.Trait == trait)
            .Average(q => (answers[q.Id] - 3) / 2.0 * (q.IsReversed ? -1 : 1));

    private static List<string> Reasons(IReadOnlyDictionary<int, int> answers, int trackId, bool isFlat)
    {
        var liked = CareerQuizCatalog.Interests
            .Where(q => q.TrackId == trackId && answers[q.Id] >= 4)
            .OrderByDescending(q => answers[q.Id])
            .Select(q => $"You like {LowerFirst(q.Text)}.")
            .ToList();
        var chosen = ChosenActivities(answers, trackId).Select(c => $"You chose this over other work: {LowerFirst(c.Text)}.");
        var strengths = CareerQuizCatalog.TraitNeeds[trackId]
            .Where(n => Math.Sign(n.Weight) * Trait(answers, n.Trait) >= StrongTrait)
            .Select(n => StrengthText(n.Trait, n.Weight > 0));

        // One reason of each kind first, because three similar ones explain less.
        var reasons = liked.Take(1).Concat(chosen.Take(1)).Concat(strengths.Take(1)).Concat(liked.Skip(1)).Take(3).ToList();
        if (reasons.Count == 0)
            reasons.Add(isFlat
                ? "You liked its activities about as much as those of the other tracks."
                : "Its activities interested you at least as much as the average track.");
        return reasons;
    }

    private static string WatchOut(IReadOnlyDictionary<int, int> answers, int trackId) =>
        CareerQuizCatalog.TraitNeeds[trackId]
            .Select(n => new { Need = n, Fit = Math.Sign(n.Weight) * Trait(answers, n.Trait) })
            .Where(x => x.Fit <= -StrongTrait)
            .OrderBy(x => x.Fit * Math.Abs(x.Need.Weight))
            .Select(x => WatchOutText(x.Need.Trait, x.Need.Weight > 0))
            .FirstOrDefault(string.Empty);

    private static string LowerFirst(string text) => char.ToLowerInvariant(text[0]) + text[1..];

    private static string StrengthText(WorkTrait trait, bool needsTrait) => trait switch
    {
        WorkTrait.Precision => "You check details, and this work rewards that.",
        WorkTrait.Creativity => "You look for new ways to do things.",
        WorkTrait.Analysis => "You take problems apart before you solve them.",
        WorkTrait.People when needsTrait => "You get energy from working with others.",
        WorkTrait.People => "You focus well on your own.",
        WorkTrait.Ambiguity => "You are comfortable starting before everything is clear.",
        WorkTrait.Calm => "You think clearly when time is short.",
        _ => throw new ArgumentOutOfRangeException(nameof(trait))
    };

    /// <summary>Describes the work and something that helps. It never describes a weakness of the person.</summary>
    private static string WatchOutText(WorkTrait trait, bool needsTrait) => trait switch
    {
        WorkTrait.Precision => "Small details matter in this work. A checklist makes them easier to catch.",
        WorkTrait.Creativity => "This work often asks for new ideas. Looking at how others solved something is a good start.",
        WorkTrait.Analysis => "This work often needs step-by-step thinking. It gets easier with practice.",
        WorkTrait.People when needsTrait => "You will often talk to others in this work. Look for a team that also leaves you quiet time.",
        WorkTrait.People => "This work can mean long hours of focus alone. Look for a team that works closely together.",
        WorkTrait.Ambiguity => "The answer is often unclear at the start of this work. Small first steps help.",
        WorkTrait.Calm => "Urgent problems are part of this work. A team that shares them makes a big difference.",
        _ => throw new ArgumentOutOfRangeException(nameof(trait))
    };
}

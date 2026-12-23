using InsightHub.Infrastructure.Services;

namespace InsightHub.Tests;

public class CareerQuizScorerTests
{
    private const int Frontend = 3;
    private const int Cybersecurity = 6;
    private static readonly int[] TrackIds = Enumerable.Range(2, 9).ToArray();

    public static TheoryData<int> Tracks => new(TrackIds);

    [Fact]
    public void Every_track_gets_the_same_chances()
    {
        Assert.Equal(Enumerable.Range(201, 45), CareerQuizCatalog.Questions.Select(q => q.Id));
        Assert.Equal(45, CareerQuizCatalog.Questions.Select(q => q.Text).Distinct().Count());
        Assert.All(CareerQuizCatalog.Questions, q => Assert.InRange(q.Text.Length, 1, 300));

        foreach (var trackId in TrackIds)
        {
            Assert.Equal(3, CareerQuizCatalog.Interests.Count(q => q.TrackId == trackId));
            Assert.Equal(2, CareerQuizCatalog.Scenarios.Count(q => q.Choices.Any(c => c.TrackId == trackId)));
        }

        // One statement and one reversed statement, so agreeing with everything says nothing.
        Assert.All(CareerQuizCatalog.WorkStyle.GroupBy(q => q.Trait),
            trait => Assert.Equal([false, true], trait.Select(q => q.IsReversed).Order()));
        Assert.Equal(6, CareerQuizCatalog.WorkStyle.Select(q => q.Trait).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Tracks))]
    public void The_track_that_a_person_likes_comes_first_in_every_answering_style(int trackId)
    {
        foreach (var (liked, other) in new[] { (5, 1), (5, 4), (3, 1), (4, 2) })
        {
            var outcome = CareerQuizScorer.Score(Person(trackId, liked, other));

            Assert.Equal(trackId, outcome.Tracks[0].TrackId);
            Assert.Equal(QuizClarity.Clear, outcome.Clarity);
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void The_same_answer_everywhere_never_gives_a_confident_result(int interest)
    {
        for (var choice = 1; choice <= 3; choice++)
        {
            var outcome = CareerQuizScorer.Score(Answers(_ => interest, _ => choice, _ => interest));

            Assert.Equal(QuizClarity.Close, outcome.Clarity);
            Assert.All(outcome.Tracks, t => Assert.InRange(t.Score, 0, 70));
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Nothing_is_recommended_to_a_person_who_dislikes_everything(int interest) =>
        Assert.Empty(CareerQuizScorer.Score(Answers(_ => interest, _ => 1, _ => 3)).Tracks);

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void The_same_answer_to_every_statement_favors_no_track(int statement)
    {
        var answers = Answers(_ => 3, _ => 1, _ => statement);

        Assert.All(TrackIds, trackId => Assert.Equal(50, CareerQuizScorer.WorkStyleFit(answers, trackId)));
    }

    [Fact]
    public void A_disliked_track_is_not_used_to_fill_the_list()
    {
        var outcome = CareerQuizScorer.Score(Person(Frontend, liked: 5, other: 1));

        Assert.Equal(Frontend, Assert.Single(outcome.Tracks).TrackId);
    }

    [Fact]
    public void One_different_answer_does_not_hide_the_tracks_that_are_as_good()
    {
        var answers = Answers(q => q.Id == 205 ? 5 : 3, _ => 1, _ => 3);

        var outcome = CareerQuizScorer.Score(answers);

        Assert.Equal(3, outcome.Tracks.Count);
        Assert.Equal(QuizClarity.Close, outcome.Clarity);
    }

    [Fact]
    public void Someone_who_likes_every_track_still_sees_three()
    {
        var outcome = CareerQuizScorer.Score(Person(Frontend, liked: 5, other: 4));

        Assert.Equal(3, outcome.Tracks.Count);
        Assert.Equal(Frontend, outcome.Tracks[0].TrackId);
        Assert.Equal(QuizClarity.Clear, outcome.Clarity);
    }

    [Fact]
    public void Two_equally_liked_tracks_are_reported_as_close()
    {
        var answers = Answers(
            q => q.TrackId is Frontend or Cybersecurity ? 5 : 2,
            q => q.Choices.FirstOrDefault(c => c.TrackId is Frontend or Cybersecurity)?.Value ?? 1,
            _ => 3);

        var outcome = CareerQuizScorer.Score(answers);

        Assert.Equal([Frontend, Cybersecurity], outcome.Tracks.Take(2).Select(t => t.TrackId).Order());
        Assert.Equal(QuizClarity.Close, outcome.Clarity);
    }

    [Fact]
    public void Work_style_decides_between_equally_liked_tracks()
    {
        int First(bool calm) => CareerQuizScorer.Score(Answers(
            q => q.TrackId is Frontend or Cybersecurity ? 5 : 2,
            q => q.Choices.FirstOrDefault(c => c.TrackId is Frontend or Cybersecurity)?.Value ?? 1,
            q => q.Trait switch
            {
                WorkTrait.Calm => calm != q.IsReversed ? 5 : 1,
                WorkTrait.Creativity => calm != q.IsReversed ? 1 : 5,
                _ => 3
            })).Tracks[0].TrackId;

        Assert.Equal(Cybersecurity, First(calm: true));
        Assert.Equal(Frontend, First(calm: false));
    }

    [Fact]
    public void Reasons_repeat_only_what_the_person_said()
    {
        var answers = Person(Cybersecurity, liked: 5, other: 1);
        var liked = CareerQuizCatalog.Interests.First(q => q.TrackId == Cybersecurity);
        foreach (var question in CareerQuizCatalog.Interests.Where(q => q.TrackId == Cybersecurity && q != liked))
            answers[question.Id] = 3;

        var reasons = CareerQuizScorer.Score(answers).Tracks[0].Reasons;

        Assert.InRange(reasons.Count, 1, 3);
        Assert.Contains(reasons, r => r.Contains(liked.Text[1..]));
        Assert.DoesNotContain(reasons, r => CareerQuizCatalog.Interests.Any(q => q != liked && r.Contains(q.Text[1..])));
    }

    [Fact]
    public void A_point_to_watch_is_shown_only_for_a_real_gap()
    {
        var neutral = Person(Cybersecurity, liked: 5, other: 1);
        Assert.Empty(CareerQuizScorer.Score(neutral).Tracks[0].WatchOut);

        foreach (var question in CareerQuizCatalog.WorkStyle.Where(q => q.Trait == WorkTrait.Calm))
            neutral[question.Id] = question.IsReversed ? 5 : 1;
        Assert.Contains("Urgent problems", CareerQuizScorer.Score(neutral).Tracks[0].WatchOut);
    }

    private static Dictionary<int, int> Person(int trackId, int liked, int other) => Answers(
        q => q.TrackId == trackId ? liked : other,
        q => q.Choices.FirstOrDefault(c => c.TrackId == trackId)?.Value ?? 1,
        _ => 3);

    private static Dictionary<int, int> Answers(
        Func<InterestQuestion, int> interest, Func<ScenarioQuestion, int> scenario, Func<WorkStyleQuestion, int> style) =>
        CareerQuizCatalog.Interests.Select(q => (q.Id, Value: interest(q)))
            .Concat(CareerQuizCatalog.Scenarios.Select(q => (q.Id, Value: scenario(q))))
            .Concat(CareerQuizCatalog.WorkStyle.Select(q => (q.Id, Value: style(q))))
            .ToDictionary(a => a.Id, a => a.Value);
}

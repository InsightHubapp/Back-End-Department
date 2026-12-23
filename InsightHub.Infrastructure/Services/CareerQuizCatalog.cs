namespace InsightHub.Infrastructure.Services;

public enum WorkTrait { Precision, Creativity, Analysis, People, Ambiguity, Calm }

public record QuizChoice(int Value, string Text, int? TrackId = null);

public abstract record QuizQuestion(int Id, string Text, IReadOnlyList<QuizChoice> Choices);

/// <summary>An activity of one track, described for someone who has never tried it.</summary>
public record InterestQuestion(int Id, int TrackId, string Text)
    : QuizQuestion(Id, Text, CareerQuizCatalog.LikeScale);

/// <summary>A choice between the activities of three tracks.</summary>
public record ScenarioQuestion(int Id, string Text, IReadOnlyList<QuizChoice> Choices)
    : QuizQuestion(Id, Text, Choices);

public record WorkStyleQuestion(int Id, WorkTrait Trait, bool IsReversed, string Text)
    : QuizQuestion(Id, Text, CareerQuizCatalog.AgreeScale);

/// <summary>A trait that the work of a track needs. A negative weight needs the opposite of the trait.</summary>
public record TraitNeed(WorkTrait Trait, double Weight);

/// <summary>
/// The questions of the career quiz and what they mean. A question that changes its meaning needs a new id, because
/// stored answers refer to it. Every track has three activities and two scenarios, so all have the same chances.
/// </summary>
public static class CareerQuizCatalog
{
    private const int Backend = 2, Frontend = 3, Mobile = 4, Game = 5, Cybersecurity = 6, Embedded = 7, Ai = 8, Qa = 9, Data = 10;

    internal static readonly IReadOnlyList<QuizChoice> LikeScale =
        Scale("Strongly dislike", "Dislike", "Not sure", "Like", "Strongly like");

    internal static readonly IReadOnlyList<QuizChoice> AgreeScale =
        Scale("Strongly disagree", "Disagree", "Neutral", "Agree", "Strongly agree");

    public static readonly IReadOnlyList<InterestQuestion> Interests =
    [
        new(201, Backend, "Planning how information is stored so that it is easy to find later"),
        new(202, Backend, "Working out the steps that happen behind the scenes after someone places an online order"),
        new(203, Backend, "Keeping a busy service running when thousands of people use it at once"),

        new(204, Frontend, "Arranging text, images and buttons so that a web page is easy to use"),
        new(205, Frontend, "Adjusting colors, fonts and spacing until a page looks right"),
        new(206, Frontend, "Turning a drawing of a web page into a real page that people can click"),

        new(207, Mobile, "Building an app that people use on the go"),
        new(208, Mobile, "Deciding what an app should do when the phone loses its connection"),
        new(209, Mobile, "Making a useful tool fit on a small touch screen"),

        new(210, Game, "Inventing the rules and levels of a game"),
        new(211, Game, "Adjusting a challenge until it is hard but still fun"),
        new(212, Game, "Creating a world with its own characters and story"),

        new(213, Cybersecurity, "Thinking like an intruder to find a way into a protected system"),
        new(214, Cybersecurity, "Investigating a suspicious login to find out what happened"),
        new(215, Cybersecurity, "Deciding who may open which files, and closing every gap"),

        new(216, Embedded, "Programming a small device that reacts to light, heat or movement"),
        new(217, Embedded, "Connecting electronic parts and testing whether they work together"),
        new(218, Embedded, "Finding out whether a fault is in the wiring or in the program"),

        new(219, Ai, "Teaching a computer to recognize things in photos by showing it examples"),
        new(220, Ai, "Running experiments to see which method makes the best predictions"),
        new(221, Ai, "Using mathematics to understand why a prediction was wrong"),

        new(222, Qa, "Using a product in unexpected ways to see whether it breaks"),
        new(223, Qa, "Writing down a problem so clearly that someone else can repeat it"),
        new(224, Qa, "Going through a product step by step before it is released"),

        new(225, Data, "Searching sales numbers for the reason behind a sudden drop"),
        new(226, Data, "Choosing a chart that makes a result easy to understand"),
        new(227, Data, "Cleaning up a messy table so that its numbers can be trusted")
    ];

    /// <summary>Tracks that are easily confused compete directly in at least one scenario.</summary>
    public static readonly IReadOnlyList<ScenarioQuestion> Scenarios =
    [
        new(228, "A shop is losing customers. Which part of the work would you pick?",
        [
            new(1, "Teaching a program to predict who will leave next", Ai),
            new(2, "Studying past sales to find the reason", Data),
            new(3, "Going through the shop's website as a customer to find what goes wrong", Qa)
        ]),
        new(229, "Your team is making something for children. Which part would you pick?",
        [
            new(1, "Making the web page that families see first", Frontend),
            new(2, "Building the phone app that they take everywhere", Mobile),
            new(3, "Inventing the game that they play in it", Game)
        ]),
        new(230, "A hospital is getting a new patient system. Which part would you pick?",
        [
            new(1, "Planning how records are stored and shared between departments", Backend),
            new(2, "Making the bedside device that measures the pulse", Embedded),
            new(3, "Making sure that nobody can open records they should not see", Cybersecurity)
        ]),
        new(231, "A new online game comes out next week. Which part would you pick?",
        [
            new(1, "Stopping people from stealing the accounts of players", Cybersecurity),
            new(2, "Playing it in every odd way to find what is still broken", Qa),
            new(3, "Adjusting the levels so that players keep having fun", Game)
        ]),
        new(232, "An online store has grown quickly. Which part would you pick?",
        [
            new(1, "Making the report that shows what sells and why", Data),
            new(2, "Rebuilding how orders are handled so that none gets lost", Backend),
            new(3, "Improving the pages so that buying feels easy", Frontend)
        ]),
        new(233, "You have a free month to make anything you like. Which one would you pick?",
        [
            new(1, "A phone app that solves a small daily problem", Mobile),
            new(2, "A program that learns to recognize plants in photos", Ai),
            new(3, "A gadget that waters plants when the soil is dry", Embedded)
        ])
    ];

    public static readonly IReadOnlyList<WorkStyleQuestion> WorkStyle =
    [
        new(234, WorkTrait.Precision, false, "I check small details even when nobody asks me to."),
        new(235, WorkTrait.Precision, true, "I would rather finish quickly than go over my work again."),
        new(236, WorkTrait.Creativity, false, "I often look for an unusual way to do something."),
        new(237, WorkTrait.Creativity, true, "I prefer a proven way of doing things to inventing a new one."),
        new(238, WorkTrait.Analysis, false, "I break a problem into parts before I try to solve it."),
        new(239, WorkTrait.Analysis, true, "I trust my first feeling more than a long analysis."),
        new(240, WorkTrait.People, false, "I get more energy from working with others than from working alone."),
        new(241, WorkTrait.People, true, "I do my best work alone, without interruptions."),
        new(242, WorkTrait.Ambiguity, false, "I am comfortable starting before everything is clear."),
        new(243, WorkTrait.Ambiguity, true, "I get uneasy when a plan changes suddenly."),
        new(244, WorkTrait.Calm, false, "I think clearly when something goes wrong and time is short."),
        new(245, WorkTrait.Calm, true, "Urgent problems make it hard for me to focus.")
    ];

    /// <summary>
    /// A first estimate, not measured on real employees. That is why work style has the smallest weight in the score.
    /// </summary>
    public static readonly IReadOnlyDictionary<int, IReadOnlyList<TraitNeed>> TraitNeeds =
        new Dictionary<int, IReadOnlyList<TraitNeed>>
        {
            [Backend] = [new(WorkTrait.Analysis, 1), new(WorkTrait.Precision, 1), new(WorkTrait.People, -0.5)],
            [Frontend] = [new(WorkTrait.Creativity, 1), new(WorkTrait.Precision, 0.5), new(WorkTrait.People, 0.5)],
            [Mobile] = [new(WorkTrait.Creativity, 1), new(WorkTrait.Ambiguity, 0.5), new(WorkTrait.People, 0.5)],
            [Game] = [new(WorkTrait.Creativity, 1), new(WorkTrait.Ambiguity, 1)],
            [Cybersecurity] = [new(WorkTrait.Calm, 1), new(WorkTrait.Precision, 1), new(WorkTrait.Analysis, 0.5)],
            [Embedded] = [new(WorkTrait.Precision, 1), new(WorkTrait.Analysis, 0.5), new(WorkTrait.People, -0.5)],
            [Ai] = [new(WorkTrait.Analysis, 1), new(WorkTrait.Ambiguity, 1)],
            [Qa] = [new(WorkTrait.Precision, 1), new(WorkTrait.People, 0.5), new(WorkTrait.Calm, 0.5)],
            [Data] = [new(WorkTrait.Analysis, 1), new(WorkTrait.Precision, 0.5), new(WorkTrait.People, 0.5)]
        };

    public static readonly IReadOnlyList<QuizQuestion> Questions = [.. Interests, .. Scenarios, .. WorkStyle];

    private static readonly Dictionary<int, QuizQuestion> ById = Questions.ToDictionary(q => q.Id);

    public static bool Contains(int questionId) => ById.ContainsKey(questionId);

    public static bool IsValidAnswer(int questionId, int value) =>
        ById.TryGetValue(questionId, out var question) && question.Choices.Any(c => c.Value == value);

    private static QuizChoice[] Scale(params string[] labels) =>
        labels.Select((label, index) => new QuizChoice(index + 1, label)).ToArray();
}

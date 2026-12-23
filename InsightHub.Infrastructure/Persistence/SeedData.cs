using InsightHub.Domain.Entities;
using InsightHub.Domain.Enums;
using InsightHub.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace InsightHub.Infrastructure.Persistence;

public static class SeedData
{
    private static readonly Dictionary<string, int[]> TracksByCategory = new()
    {
        ["IT Jobs"] = [2, 3, 4, 5, 6, 7, 8, 9, 10],
        ["Creative & Design Jobs"] = [3, 5],
        ["Engineering Jobs"] = [7],
        ["Scientific & QA Jobs"] = [8, 9, 10]
    };

    public static async Task InitializeAsync(AppDbContext db)
    {
        if (!await db.Tracks.AnyAsync())
        {
            var tracks = new List<Track>
            {
                new Track { Id = 2, Name = "Backend Dev", Description = "Server-side logic, database management, and API development.", RequiredSkills = "C# (.NET), SQL Server, Entity Framework, RESTful APIs, JWT" },
                new Track { Id = 3, Name = "Frontend Dev", Description = "Creating the visual elements and interactive user interface.", RequiredSkills = "HTML5, CSS3, JavaScript (ES6+), React.js/Angular" },
                new Track { Id = 4, Name = "Mobile Dev", Description = "Develops applications for iOS and Android platforms.", RequiredSkills = "Dart (Flutter), State Management, Firebase" },
                new Track { Id = 5, Name = "Game Dev", Description = "Designing game mechanics and interactive environments.", RequiredSkills = "C#, Unity Engine, Game Physics, Basic 3D Math" },
                new Track { Id = 6, Name = "Cybersecurity", Description = "Protects systems, networks, and data from digital attacks.", RequiredSkills = "Networking (TCP/IP), Linux, OWASP Top 10" },
                new Track { Id = 7, Name = "Embedded", Description = "Programming microcontrollers and hardware devices.", RequiredSkills = "Embedded C/C++, ARM Cortex, UART/I2C/SPI" },
                new Track { Id = 8, Name = "AI/ML", Description = "Builds systems that learn from data to make predictions.", RequiredSkills = "Python, Statistics, Linear Algebra, TensorFlow/PyTorch" },
                new Track { Id = 9, Name = "QA/Testing", Description = "Ensures software quality through manual and automated testing.", RequiredSkills = "Manual Testing, Selenium, Bug Reporting, SQL" },
                new Track { Id = 10, Name = "Data Analysis", Description = "Analyzes raw data to uncover trends and insights.", RequiredSkills = "Advanced Excel, SQL, Power BI/Tableau, Python" }
            };

            using var trx = await db.Database.BeginTransactionAsync();
            try
            {
                await db.Database.ExecuteSqlRawAsync("SET IDENTITY_INSERT Tracks ON");
                await db.Tracks.AddRangeAsync(tracks);
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlRawAsync("SET IDENTITY_INSERT Tracks OFF");
                await trx.CommitAsync();
            }
            catch
            {
                await trx.RollbackAsync();
                throw;
            }
        }

        await AddMissingCategoriesAsync(db);

        var existingIds = await db.Questions
            .AsNoTracking()
            .Select(q => q.Id)
            .ToListAsync();

        var existingSet = existingIds.ToHashSet();

        var questions = BuildQuestions()
            .Where(q => !existingSet.Contains(q.Id))
            .ToList();

        if (questions.Any())
        {
            using var trx = await db.Database.BeginTransactionAsync();
            try
            {
                await db.Database.ExecuteSqlRawAsync("SET IDENTITY_INSERT Questions ON");
                await db.Questions.AddRangeAsync(questions);
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlRawAsync("SET IDENTITY_INSERT Questions OFF");
                await trx.CommitAsync();
            }
            catch
            {
                await trx.RollbackAsync();
                throw;
            }
        }

        // One version stored 3 here, but the app offers 1 to 5.
        await db.Questions
            .Where(q => q.Id == 112 && q.MaxValue == 3)
            .ExecuteUpdateAsync(set => set.SetProperty(q => q.MaxValue, 5));

        if (!await db.QuestionOptions.AnyAsync())
        {
            var options = new List<QuestionOption>
            {
                new QuestionOption { QuestionId = 113, Text = "Remote", NumericValue = 1 },
                new QuestionOption { QuestionId = 113, Text = "Office", NumericValue = 2 },
                new QuestionOption { QuestionId = 113, Text = "Hybrid", NumericValue = 3 },

                new QuestionOption { QuestionId = 114, Text = "Startup", NumericValue = 1 },
                new QuestionOption { QuestionId = 114, Text = "Mid-size", NumericValue = 2 },
                new QuestionOption { QuestionId = 114, Text = "Corporate", NumericValue = 3 },

                new QuestionOption { QuestionId = 115, Text = "Technical", NumericValue = 1 },
                new QuestionOption { QuestionId = 115, Text = "Managerial", NumericValue = 2 },
                new QuestionOption { QuestionId = 115, Text = "Balanced", NumericValue = 3 }
            };

            await db.QuestionOptions.AddRangeAsync(options);
            await db.SaveChangesAsync();
        }
    }

    public static async Task SeedEmployeeResponsesAsync(AppDbContext db)
    {
        var employees = await db.Users.Where(u => u.IsEmployed).ToListAsync();
        if (!employees.Any()) return;

        var employeeIds = employees.Select(u => u.Id).ToList();
        var insightQuestionIds = Enumerable.Range(101, 20).ToList();

        var existingResponses = await db.SurveyResponses
            .Where(r => employeeIds.Contains(r.UserId) && insightQuestionIds.Contains(r.QuestionId))
            .ToListAsync();

        if (existingResponses.Any())
        {
            db.SurveyResponses.RemoveRange(existingResponses);
            await db.SaveChangesAsync();
        }

        var random = new Random();
        var responsesToSeed = new List<SurveyResponse>();

        foreach (var employee in employees)
        {
            foreach (var qId in insightQuestionIds)
            {
                int val;
                if (qId >= 113 && qId <= 115)
                    val = random.Next(1, 4);
                else
                    val = random.Next(3, 6);

                responsesToSeed.Add(new SurveyResponse
                {
                    UserId = employee.Id,
                    QuestionId = qId,
                    AnswerValue = val
                });
            }
        }

        if (responsesToSeed.Any())
        {
            await db.SurveyResponses.AddRangeAsync(responsesToSeed);
            await db.SaveChangesAsync();
        }
    }

    private static List<Question> BuildQuestions()
    {
        var result = new List<Question>();
        int order = 1;

        void AddEmployed(int id, string text) =>
            result.Add(new Question { Id = id, Text = text, Type = QuestionType.Scale, AppliesTo = TargetGroup.Employed, Order = order++, MaxValue = 5, IsCareerQuiz = false });

        void AddShared(int id, string text) =>
            result.Add(new Question { Id = id, Text = text, Type = QuestionType.Scale, AppliesTo = TargetGroup.Both, Order = order++, MaxValue = 5, IsCareerQuiz = false });

        void AddChoice(int id, string text, int maxValue) =>
            result.Add(new Question { Id = id, Text = text, Type = QuestionType.MultiChoice, AppliesTo = TargetGroup.Both, IsCareerQuiz = false, Order = order++, MaxValue = maxValue, TrackId = null });

        // [101-110] Behavioral
        AddEmployed(101, "How consistently do you finish tasks on time?");
        AddEmployed(102, "How well do you handle feedback and adapt?");
        AddEmployed(103, "How comfortable are you working in a team?");
        AddEmployed(104, "How strong is your problem-solving approach?");
        AddEmployed(105, "How proactive are you in learning new skills?");
        AddEmployed(106, "How clearly do you communicate technical ideas?");
        AddEmployed(107, "How well do you prioritize tasks under pressure?");
        AddEmployed(108, "How often do you take ownership of outcomes?");
        AddEmployed(109, "How effectively do you collaborate across roles?");
        AddEmployed(110, "How resilient are you when facing setbacks?");

        // [111-120] Shared
        AddShared(111, "How aligned are you with your current field?");
        AddShared(112, "How would you rate your experience level?");
        AddChoice(113, "Preferred work environment.", 3);
        AddChoice(114, "Preferred company size.", 3);
        AddChoice(115, "Preferred role style.", 3);
        AddShared(116, "How do you rate your technical level?");
        AddShared(117, "How do you rate your soft skills?");
        AddShared(118, "How satisfied are you with your current salary?");
        AddShared(119, "How satisfied are you with your work-life balance?");
        AddShared(120, "How satisfied are you with your career direction?");

        // [201-245] Career quiz. The catalogue is what counts. These rows exist because stored answers refer to them.
        // Older databases also have the questions 121-160 of the old quiz, which are no longer asked.
        foreach (var question in CareerQuizCatalog.Questions)
        {
            result.Add(new Question
            {
                Id = question.Id,
                Text = question.Text,
                Type = QuestionType.MultiChoice,
                AppliesTo = TargetGroup.Unemployed,
                IsCareerQuiz = true,
                Order = order++,
                MaxValue = question.Choices.Count,
                TrackId = (question as InterestQuestion)?.TrackId
            });
        }

        return result;
    }

    /// <summary>
    /// A label row belongs to one track, so a category of several tracks needs one row for each. Older databases have
    /// only one row per category.
    /// </summary>
    private static async Task AddMissingCategoriesAsync(AppDbContext db)
    {
        var trackIds = await db.Tracks.Select(t => t.Id).ToListAsync();
        var existing = (await db.CategoryLabels.Select(c => new { c.TrackId, c.Name }).ToListAsync()).ToHashSet();

        foreach (var (name, tracks) in TracksByCategory)
        {
            foreach (var trackId in tracks.Intersect(trackIds))
            {
                if (!existing.Contains(new { TrackId = trackId, Name = name }))
                    db.CategoryLabels.Add(new CategoryLabel { TrackId = trackId, Name = name });
            }
        }

        await db.SaveChangesAsync();
    }
}

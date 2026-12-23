using Hangfire;
using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using InsightHub.Domain.Entities;
using InsightHub.Infrastructure.Persistence;
using InsightHub.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System.Globalization;

namespace InsightHub.Services
{
    public class JobsSyncService : IJobsSyncService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<JobsSyncService> _logger;

        public JobsSyncService(IServiceProvider serviceProvider, ILogger<JobsSyncService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        [DisableConcurrentExecution(timeoutInSeconds: 60)]
        [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 900, 3600 })]
        public async Task RunJobSyncPublic()
        {
            using var scope = _serviceProvider.CreateScope();

            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var adzunaService = scope.ServiceProvider.GetRequiredService<AdzunaService>();

            await RunJobSync(context, adzunaService);
        }

        private async Task RunJobSync(AppDbContext context, AdzunaService adzunaService)
        {
            // The first category with a matching word wins, so the order matters:
            // "penetration tester" must be checked before "tester".
            var categoryMap = new Dictionary<string, List<string>>
            {
                ["Backend Dev"] = new() { "backend", "back-end", "back end", "node", "django", "flask", "spring", "springboot", "laravel", "php", "asp.net", ".net", "dotnet", "golang", "rest api" },
                ["Frontend Dev"] = new() { "frontend", "front-end", "front end", "web developer", "react", "angular", "vue", "javascript", "typescript", "html", "css" },
                ["Full Stack"] = new() { "fullstack", "full-stack", "full stack", "mern", "mean", "lamp" },
                ["Mobile Dev"] = new() { "mobile", "android", "ios", "flutter", "react native", "swift", "kotlin" },
                ["Game Dev"] = new() { "game", "gameplay", "unity", "unreal", "godot" },
                ["Cybersecurity"] = new() { "cybersecurity", "security", "penetration", "soc analyst", "soc engineer", "ethical hacker", "devsecops" },
                ["Q/A Testing"] = new() { "tester", "qa", "automation", "selenium", "cypress", "playwright", "sdet" },
                ["Embedded"] = new() { "embedded", "firmware", "iot", "microcontroller", "raspberry pi" },
                ["Data Analysis"] = new() { "data analyst", "data engineer", "data scientist", "business analyst", "bi", "etl", "sql", "mysql", "postgresql", "power bi", "powerbi", "tableau" },
                ["AI/ML"] = new() { "ai", "genai", "machine learning", "ml", "nlp", "llm", "computer vision", "mlops" },
            };

            var searchKeywords = new List<string>
            {
                "backend developer","nodejs developer","django developer",
                "laravel developer","dotnet developer","php developer",
                "golang developer","spring boot developer",

                "frontend developer","react developer",
                "angular developer","vue developer","web developer",

                "fullstack developer","full stack developer",

                "mobile developer","android developer",
                "ios developer","flutter developer","react native developer",

                "game developer","unity developer","unreal developer",

                "qa engineer","automation tester","software tester","sdet",

                "embedded engineer","firmware engineer","iot developer",

                "data analyst","data engineer","data scientist","business analyst",

                "machine learning engineer","ai engineer","mlops engineer",

                "cybersecurity engineer","penetration tester","soc analyst"
            };

            var existingIds = await context.JobOffers
                .Where(x => x.ExternalId != null)
                .Select(x => x.ExternalId!)
                .ToHashSetAsync(StringComparer.OrdinalIgnoreCase);
            var failures = new SyncFailures();
            var added = 0;

            foreach (var keyword in searchKeywords)
            {
                for (int page = 1; page <= 2; page++)
                {
                    AdzunaResponse? data;
                    try
                    {
                        data = JsonConvert.DeserializeObject<AdzunaResponse>(await adzunaService.GetJobs(keyword, page));
                        failures.Succeeded();
                    }
                    catch (Exception ex)
                    {
                        failures.Add($"'{keyword}' page {page}", ex);
                        break;
                    }

                    if (data?.results == null || !data.results.Any())
                        break;

                    var uniqueResults = data.results
                        .Where(x => x.id != null)
                        .GroupBy(x => x.id)
                        .Select(g => g.First());
                    var newJobs = new List<JobOffer>();

                    foreach (var item in uniqueResults)
                    {
                        var externalId = item.id?.ToString();
                        if (string.IsNullOrEmpty(externalId)) continue;

                        if (existingIds.Contains(externalId)) continue;

                        if (string.IsNullOrEmpty(item.title) ||
                            string.IsNullOrEmpty(item.company?.display_name) ||
                            string.IsNullOrEmpty(item.location?.display_name) ||
                            string.IsNullOrEmpty(item.description) ||
                            string.IsNullOrEmpty(item.redirect_url) ||
                            !DateTimeOffset.TryParse(item.created, CultureInfo.InvariantCulture,
                                DateTimeStyles.AssumeUniversal, out var created))
                            continue;

                        string? category = categoryMap
                            .FirstOrDefault(entry => entry.Value.Any(k => TextMatch.ContainsWord(item.title, k)))
                            .Key;

                        if (category == null) continue;

                        existingIds.Add(externalId);

                        newJobs.Add(new JobOffer
                        {
                            ExternalId = externalId,
                            Title = item.title,
                            CompanyName = item.company.display_name,
                            Location = item.location.display_name,
                            Description = item.description,
                            RedirectUrl = item.redirect_url,
                            Category = category,
                            CreatedDate = created.UtcDateTime,
                            FetchedAt = DateTime.UtcNow
                        });
                    }

                    await context.AddSkippingDuplicatesAsync(newJobs);
                    added += newJobs.Count;
                }

                if (failures.ShouldStop)
                    break;
            }

            await context.Database.ExecuteSqlRawAsync(@"
                UPDATE JobOffers SET Category = 'Mobile Dev'
                WHERE LOWER(Title) LIKE '%mobile%'
                   OR LOWER(Title) LIKE '%react native%';

                UPDATE JobOffers SET Category = 'Full Stack'
                WHERE LOWER(Title) LIKE '%full stack%'
                   OR LOWER(Title) LIKE '%full-stack%'
                   OR LOWER(Title) LIKE '%fullstack%';

                UPDATE JobOffers SET Category = 'AI/ML'
                WHERE Category = 'Data Analysis'
                  AND (
                        ' ' + LOWER(Title) + ' ' LIKE '%[^a-z0-9]ai[^a-z0-9]%'
                     OR LOWER(Title) LIKE '%genai%'
                     OR LOWER(Title) LIKE '%machine learning%'
                     OR LOWER(Title) LIKE '%mlops%'
                  );
            ");

            var cutoffDate = DateTime.UtcNow.AddMonths(-3);
            var deleted = await context.Database.ExecuteSqlRawAsync(@"
                DELETE FROM JobOffers WHERE CreatedDate < {0}
            ", cutoffDate);

            _logger.LogInformation("Job sync: {New} new jobs, {Deleted} deleted because they are older than {Cutoff:yyyy-MM-dd}",
                added, deleted, cutoffDate);

            failures.ThrowIfAny();
        }
    }
}
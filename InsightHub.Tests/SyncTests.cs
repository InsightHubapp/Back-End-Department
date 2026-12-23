using InsightHub.Application.Interfaces;
using InsightHub.Application.ViewModels;
using InsightHub.Infrastructure.Persistence;
using InsightHub.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InsightHub.Tests;

[Collection(ApiCollection.Name)]
public class SyncTests(ApiFixture api)
{
    [Theory]
    [InlineData("Senior AI Engineer", "ai", true)]
    [InlineData("Retail Manager", "ai", false)]
    [InlineData("VB.NET Programmer", ".net", true)]
    [InlineData("NodeJS Developer", "node", true)]
    [InlineData("Software Testers", "tester", true)]
    public void Keywords_match_whole_words(string text, string keyword, bool expected) =>
        Assert.Equal(expected, TextMatch.ContainsWord(text, keyword));

    [Fact]
    public async Task An_article_that_fits_only_a_later_track_is_kept()
    {
        var url = $"https://example.com/{Guid.NewGuid():N}";
        var article = new NewsResponseVM
        {
            Title = "What is new in the Godot engine this year",
            Description = "A look at game development with it",
            Content = "content",
            Url = url,
            UrlToImage = "https://example.com/image.png",
            PublishedAt = DateTime.UtcNow
        };

        using var scope = api.Services.CreateScope();
        var sync = ActivatorUtilities.CreateInstance<NewsIngestionService>(scope.ServiceProvider, new SameArticleForEveryQuery(article));
        await sync.IngestAsync();

        var stored = await api.WithDbAsync(db => db.NewsArticles.Where(a => a.Url == url).ToListAsync());
        Assert.Equal("Game Dev", Assert.Single(stored).Track);
    }

    [Fact]
    public async Task Every_track_has_all_its_categories_also_in_an_older_database()
    {
        await api.WithDbAsync(async db =>
        {
            await db.CategoryLabels.Where(c => c.TrackId != 9).ExecuteDeleteAsync();
            await SeedData.InitializeAsync(db);
            await SeedData.InitializeAsync(db);
        });

        var labels = await api.WithDbAsync(db => db.CategoryLabels.ToListAsync());

        Assert.Equal(9, labels.Count(c => c.Name == "IT Jobs"));
        Assert.Equal(["IT Jobs", "Scientific & QA Jobs"], labels.Where(c => c.TrackId == 8).Select(c => c.Name).Order());
    }

    [Fact]
    public Task The_migrations_match_the_model() => api.WithDbAsync(db =>
    {
        Assert.False(db.Database.HasPendingModelChanges());
        return Task.CompletedTask;
    });

    private sealed class SameArticleForEveryQuery(NewsResponseVM article) : INewsService
    {
        public Task<List<NewsResponseVM>> GetRawNewsAsync(string query, string[]? keywords = null, int page = 1) =>
            Task.FromResult(new List<NewsResponseVM> { article });
    }
}

using InsightHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InsightHub.Tests;

public class DummyDataTests
{
    [Theory]
    [InlineData(true, "true", true)]
    [InlineData(true, "false", false)]
    [InlineData(true, "yes", false)]
    [InlineData(true, null, false)]
    [InlineData(false, "true", false)]
    public void Invented_employees_need_development_and_the_setting(bool isDevelopment, string? setting, bool expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Seeding:MarketData"] = setting })
            .Build();

        Assert.Equal(expected, DummyDataSeeder.IsEnabled(isDevelopment, configuration));
    }
}

[Collection(ApiCollection.Name)]
public class SeedDataTests(ApiFixture api)
{
    /// <summary>One version stored 3 as the highest answer, but the app offers 1 to 5 for this question.</summary>
    [Fact]
    public async Task The_experience_question_accepts_answers_up_to_5_in_older_databases() =>
        await api.WithDbAsync(async db =>
        {
            var question = db.Questions.Where(q => q.Id == 112);
            await question.ExecuteUpdateAsync(set => set.SetProperty(q => q.MaxValue, 3));

            await SeedData.InitializeAsync(db);

            Assert.Equal(5, await question.Select(q => q.MaxValue).SingleAsync());
        });
}

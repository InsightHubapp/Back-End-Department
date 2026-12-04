using InsightHub.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;

namespace InsightHub.Tests;

public class DummyDataSeederGateTests
{
    private static IConfiguration Config(string? flag)
    {
        var values = new Dictionary<string, string?>();
        if (flag != null) values[DummyDataSeeder.EnabledConfigKey] = flag;
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Fact]
    public void Runs_in_Development_when_flag_is_true()
    {
        Assert.True(DummyDataSeeder.IsEnabled(isDevelopment: true, Config("true")));
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    [InlineData(null)]
    public void Never_runs_outside_Development(string? flag)
    {
        Assert.False(DummyDataSeeder.IsEnabled(isDevelopment: false, Config(flag)));
    }

    [Theory]
    [InlineData(null)]       // setting missing: off by default
    [InlineData("false")]
    [InlineData("yes")]      // anything that is not a boolean counts as off
    [InlineData("")]
    public void Does_not_run_in_Development_unless_flag_is_true(string? flag)
    {
        Assert.False(DummyDataSeeder.IsEnabled(isDevelopment: true, Config(flag)));
    }
}

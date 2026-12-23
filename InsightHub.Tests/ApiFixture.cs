using InsightHub.Application.Interfaces;
using InsightHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;

namespace InsightHub.Tests;

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}

/// <summary>
/// The real API on a new SQL Server database, which is deleted at the end. Mail is caught, and the keys of the external
/// services are blank, so no test can reach them. INSIGHTHUB_TEST_SQL chooses another server than LocalDB.
/// </summary>
public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string ClientIpHeader = "X-Test-Client-Ip";
    private static int _lastClient;

    private readonly string _databaseName = $"InsightHubTests_{Guid.NewGuid():N}";
    private readonly string _connectionString;

    public FakeEmailSender Mail { get; } = new();
    public FailingTable FailingTable { get; } = new();

    public ApiFixture()
    {
        var server = Environment.GetEnvironmentVariable("INSIGHTHUB_TEST_SQL")
            ?? @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";
        _connectionString = new SqlConnectionStringBuilder(server) { InitialCatalog = _databaseName }.ConnectionString;

        // Everything the API needs, because appsettings.json is not in every copy of the code.
        // Environment variables win over that file, also for the values that Program reads before Build().
        foreach (var (name, value) in new Dictionary<string, string>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Production",
            ["ConnectionStrings__DefaultConnection"] = _connectionString,
            ["Jwt__Key"] = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
            ["Jwt__Issuer"] = "InsightHub",
            ["Jwt__Audience"] = "InsightHubUsers",
            ["Adzuna__AppId"] = " ",
            ["Adzuna__AppKey"] = " ",
            ["NewsApi__ApiKey"] = " ",
            ["QuizAPI__api_key"] = " ",
            ["DataAnalysis__BaseUrl"] = "http://127.0.0.1:1"
        })
        {
            Environment.SetEnvironmentVariable(name, value);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices((context, _) =>
        {
            if (context.Configuration.GetConnectionString("DefaultConnection") != _connectionString)
                throw new InvalidOperationException("The tests must only run on their own database.");
        });

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmailSender>(Mail);
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(FailingTable));
            services.AddSingleton<IStartupFilter, ClientIpFilter>();
        });
    }

    public async Task InitializeAsync()
    {
        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connectionString).Options);
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        SqlConnection.ClearAllPools();

        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connectionString).Options);
        await db.Database.EnsureDeletedAsync();
    }

    /// <summary>Every client has its own IP address, so that tests do not share a rate limit.</summary>
    public ApiClient NewClient()
    {
        var number = Interlocked.Increment(ref _lastClient);
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(ClientIpHeader, $"10.0.{number / 256}.{number % 256}");
        return new ApiClient(client, Mail);
    }

    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public Task WithDbAsync(Func<AppDbContext, Task> action) =>
        WithDbAsync(async db => { await action(db); return true; });

    private sealed class ClientIpFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (IPAddress.TryParse(context.Request.Headers[ClientIpHeader], out var ip))
                    context.Connection.RemoteIpAddress = ip;
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}

/// <summary>Makes every query on one table fail as EF Core does when SQL Server is overloaded or restarting.</summary>
public class FailingTable : DbCommandInterceptor
{
    public const string InternalText = "likely due to a transient failure";

    public string? Name { get; set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (Name != null && command.CommandText.Contains($"[{Name}]"))
            throw new InvalidOperationException(InternalText);

        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}

public class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentDictionary<string, string> _lastBodies = new();

    public bool IsDown { get; set; }

    public string LastBodyTo(string email) => _lastBodies[email];

    public Task SendAsync(string toEmail, string subject, string htmlBody)
    {
        if (IsDown)
            throw new EmailNotSentException("The mail server is down.");

        _lastBodies[toEmail] = htmlBody;
        return Task.CompletedTask;
    }
}

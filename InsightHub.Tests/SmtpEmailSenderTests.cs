using InsightHub.Application.Interfaces;
using InsightHub.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace InsightHub.Tests;

public class SmtpEmailSenderTests
{
    [Fact]
    public Task A_missing_sender_address_is_reported() =>
        Assert.ThrowsAsync<EmailNotSentException>(() => SendAsync(port: 1, from: " "));

    [Fact]
    public async Task A_refused_connection_is_reported()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var closedPort = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        await Assert.ThrowsAsync<EmailNotSentException>(() => SendAsync(closedPort));
    }

    [Fact]
    public async Task A_silent_mail_server_is_given_up_before_the_app_does()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var time = Stopwatch.StartNew();

        await Assert.ThrowsAsync<EmailNotSentException>(
            () => SendAsync(((IPEndPoint)listener.LocalEndpoint).Port));

        Assert.InRange(time.Elapsed.TotalSeconds, 0, 9.5);
    }

    private static Task SendAsync(int port, string from = "noreply@example.com")
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["VerifierEmail:Email"] = from,
            ["VerifierEmail:AppPassword"] = "test",
            ["VerifierEmail:Host"] = "127.0.0.1",
            ["VerifierEmail:Port"] = port.ToString(),
            ["VerifierEmail:EnableSsl"] = "false"
        }).Build();

        return new SmtpEmailSender(configuration).SendAsync("user@example.com", "Subject", "<p>Body</p>");
    }
}

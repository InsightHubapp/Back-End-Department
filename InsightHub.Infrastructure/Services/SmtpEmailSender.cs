using InsightHub.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Mail;

namespace InsightHub.Infrastructure.Services;

public class SmtpEmailSender(IConfiguration configuration) : IEmailSender
{
    // The mobile app gives up after 10 seconds. SmtpClient.Timeout does not apply to asynchronous sending.
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(8);

    public async Task SendAsync(string toEmail, string subject, string htmlBody)
    {
        var settings = configuration.GetSection("VerifierEmail");
        var fromEmail = settings["Email"];
        if (string.IsNullOrWhiteSpace(fromEmail))
            throw new EmailNotSentException("VerifierEmail:Email is missing.");

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(fromEmail, "InsightHub"),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true
            };
            message.To.Add(toEmail);

            using var smtp = new SmtpClient(
                settings["Host"] ?? "smtp.gmail.com",
                settings.GetValue("Port", 587))
            {
                Credentials = new NetworkCredential(fromEmail, settings["AppPassword"]),
                EnableSsl = settings.GetValue("EnableSsl", true)
            };

            using var timeout = new CancellationTokenSource(SendTimeout);
            await smtp.SendMailAsync(message, timeout.Token);
        }
        catch (Exception ex) when (ex is SmtpException or OperationCanceledException or FormatException)
        {
            throw new EmailNotSentException("The mail server did not accept the message.", ex);
        }
    }
}

namespace InsightHub.Application.Interfaces;

public interface IEmailSender
{
    /// <summary>Throws <see cref="EmailNotSentException"/> when the mail cannot be sent.</summary>
    Task SendAsync(string toEmail, string subject, string htmlBody);
}

public class EmailNotSentException(string message, Exception? innerException = null)
    : Exception(message, innerException);

namespace Notifications.Api.Sending;

// Mock: gerçek SMTP yerine log'a yazar. Gerçekte SMTP / SendGrid / SES implementasyonu bu arayüzü uygular.
public class LogEmailSender(ILogger<LogEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        logger.LogInformation("[MOCK EMAIL] To={To} Subject={Subject} Body={Body}", to, subject, body);
        return Task.CompletedTask;
    }
}

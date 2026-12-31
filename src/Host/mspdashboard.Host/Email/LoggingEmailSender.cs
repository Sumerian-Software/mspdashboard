using mspdashboard.Identity.Contracts;

namespace mspdashboard.Host.Email;

/// <summary>
/// Used when Postmark is not configured so local and self-hosted installs still run.
/// The text body is logged so an operator can complete invite or reset without outbound mail.
/// </summary>
public sealed class LoggingEmailSender : IEmailSender {
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger) {
        _logger = logger;
    }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) {
        _logger.LogInformation(
            "Email would have been sent to {To} with subject {Subject}. Postmark is not configured. Body:{NewLine}{Body}",
            message.To,
            message.Subject,
            Environment.NewLine,
            message.TextBody);
        return Task.CompletedTask;
    }
}

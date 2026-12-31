using mspdashboard.Identity.Contracts;

namespace mspdashboard.Host.Email;

/// <summary>
/// Used when Postmark is not configured so local and self-hosted installs still run.
/// Logs recipient and subject only. Message bodies, reset codes, and reset URLs are never written.
/// </summary>
public sealed class LoggingEmailSender : IEmailSender {
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger) {
        _logger = logger;
    }

    public bool CanSend => false;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) {
        _logger.LogInformation(
            "Email would have been sent to {To} with subject {Subject}. Postmark is not configured.",
            message.To,
            message.Subject);
        return Task.CompletedTask;
    }
}

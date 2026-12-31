namespace mspdashboard.Identity.Contracts;

/// <summary>
/// Transactional email. Identity owns auth mail; other modules send through this contract.
/// </summary>
public interface IEmailSender {
    /// <summary>
    /// True when outbound mail is configured. False means sends are logged and skipped.
    /// </summary>
    bool CanSend { get; }

    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed record EmailMessage(
    string To,
    string Subject,
    string TextBody,
    string? HtmlBody = null);

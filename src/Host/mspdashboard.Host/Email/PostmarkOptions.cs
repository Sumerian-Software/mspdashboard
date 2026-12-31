namespace mspdashboard.Host.Email;

public sealed class PostmarkOptions {
    public const string SectionName = "Postmark";

    public string? ServerToken { get; set; }

    public string? FromEmail { get; set; }

    public string? FromName { get; set; }

    public string MessageStream { get; set; } = "outbound";
}

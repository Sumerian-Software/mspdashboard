namespace mspdashboard.Integrations.Entities;

public class QuickBooksConnection : VendorConnection {
    public required string ClientId { get; set; }
    public required string ClientSecretProtected { get; set; }
    public required string Environment { get; set; }
    public string? RedirectUri { get; set; }
    public string? RealmId { get; set; }
    public string? RefreshTokenProtected { get; set; }
    public string? AccessTokenProtected { get; set; }
    public DateTime? AccessTokenExpiresAt { get; set; }
    public string? OauthNonce { get; set; }
}

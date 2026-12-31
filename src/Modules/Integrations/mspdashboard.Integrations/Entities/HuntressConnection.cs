namespace mspdashboard.Integrations.Entities;

public class HuntressConnection : VendorConnection {
    public required string ApiBaseUrl { get; set; }
    public required string ApiKey { get; set; }
    public string? ApiKeyProtected { get; set; }
    public required string ApiSecretProtected { get; set; }
}

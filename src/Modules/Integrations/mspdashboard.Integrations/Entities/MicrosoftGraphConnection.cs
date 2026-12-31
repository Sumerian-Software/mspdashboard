namespace mspdashboard.Integrations.Entities;

public class MicrosoftGraphConnection : VendorConnection {
    public required string DirectoryTenantId { get; set; }
    public required string ClientId { get; set; }
    public required string ClientSecretProtected { get; set; }
}

namespace mspdashboard.Integrations.Entities;

/// <summary>
/// App-only Microsoft Graph connection to one client Entra tenant.
/// Records from this connection belong to the mapped MSP client.
/// </summary>
public class ClientGraphConnection : VendorConnection {
    public Guid EstateClientId { get; set; }
    public required string DirectoryTenantId { get; set; }
    public required string ClientId { get; set; }
    public required string ClientSecretProtected { get; set; }
    public bool? IntuneAvailable { get; set; }
    public string? IntuneMessage { get; set; }
}

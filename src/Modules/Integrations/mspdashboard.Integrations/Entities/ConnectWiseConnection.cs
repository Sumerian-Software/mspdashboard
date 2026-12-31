namespace mspdashboard.Integrations.Entities;

public class ConnectWiseConnection : VendorConnection {
    public required string InstanceUrl { get; set; }
    public required string CompanyId { get; set; }
    public required string PublicKey { get; set; }
    public required string PrivateKeyProtected { get; set; }
    public required string ClientIdProtected { get; set; }
}

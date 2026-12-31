namespace mspdashboard.Integrations.Entities;

public class NinjaOneConnection : VendorConnection {
    public required string InstanceUrl { get; set; }
    public required string ClientId { get; set; }
    public required string ClientSecretProtected { get; set; }
}

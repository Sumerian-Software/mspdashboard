namespace mspdashboard.Integrations.Entities;

public class ItGlueConnection : VendorConnection {
    public required string ApiBaseUrl { get; set; }
    public required string ApiKeyProtected { get; set; }
}

namespace mspdashboard.Integrations.Entities;

public class AutotaskConnection : VendorConnection {
    public required string Username { get; set; }
    public required string SecretProtected { get; set; }
    public required string ApiIntegrationCodeProtected { get; set; }
    public string? ZoneUrl { get; set; }
}

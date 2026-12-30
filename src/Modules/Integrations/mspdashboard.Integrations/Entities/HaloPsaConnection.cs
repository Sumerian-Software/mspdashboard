namespace mspdashboard.Integrations.Entities;

public class HaloPsaConnection : BaseTenantEntity {
    public required string InstanceUrl { get; set; }
    public required string ClientId { get; set; }
    public required string ClientSecretProtected { get; set; }
    public bool? LastCheckSucceeded { get; set; }
    public string? LastCheckFailureCode { get; set; }
    public string? LastCheckMessage { get; set; }
    public string? LastCheckLiveFact { get; set; }
    public DateTime? LastCheckedAt { get; set; }
}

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
    public bool? LastSyncSucceeded { get; set; }
    public string? LastSyncFailureCode { get; set; }
    public string? LastSyncMessage { get; set; }
    public string? LastSyncCountsJson { get; set; }
    public DateTime? LastSyncedAt { get; set; }
}

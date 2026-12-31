namespace mspdashboard.Integrations.Entities;

public abstract class VendorConnection : BaseTenantEntity {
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

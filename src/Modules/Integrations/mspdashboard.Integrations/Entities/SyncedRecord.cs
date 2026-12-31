namespace mspdashboard.Integrations.Entities;

/// <summary>
/// Read-only snapshot of one vendor record from the latest first-wave sync.
/// Password values are never stored.
/// </summary>
public class SyncedRecord : BaseTenantEntity {
    public required string Provider { get; set; }
    public required string ResourceType { get; set; }
    public required string ExternalId { get; set; }
    public required string DisplayName { get; set; }
    public required string PayloadJson { get; set; }
    public DateTime SyncedAt { get; set; }
}

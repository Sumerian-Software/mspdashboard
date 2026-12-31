namespace mspdashboard.Integrations.Entities;

/// <summary>
/// Maps one stored vendor client record onto an MSP client.
/// DisplayName is the name that tool stored, kept even if a later sync drops the snapshot.
/// </summary>
public class EstateClientSource : BaseTenantEntity {
    public Guid ClientId { get; set; }
    public required string Provider { get; set; }
    public required string ResourceType { get; set; }
    public required string ExternalId { get; set; }
    public required string DisplayName { get; set; }
}

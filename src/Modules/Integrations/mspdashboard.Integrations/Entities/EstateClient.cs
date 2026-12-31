namespace mspdashboard.Integrations.Entities;

/// <summary>
/// One MSP client assembled from vendor client records the tenant admin mapped together.
/// The display name must be a name a connected tool already stored.
/// </summary>
public class EstateClient : BaseTenantEntity {
    public required string DisplayName { get; set; }
}

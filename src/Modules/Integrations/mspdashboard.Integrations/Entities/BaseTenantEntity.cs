namespace mspdashboard.Integrations.Entities;

public abstract class BaseTenantEntity : BaseEntity {
    public Guid TenantId { get; set; }
}

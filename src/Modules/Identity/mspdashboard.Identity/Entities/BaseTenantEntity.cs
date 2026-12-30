namespace mspdashboard.Identity.Entities;

public abstract class BaseTenantEntity : BaseEntity {
    public Guid TenantId { get; set; }
}

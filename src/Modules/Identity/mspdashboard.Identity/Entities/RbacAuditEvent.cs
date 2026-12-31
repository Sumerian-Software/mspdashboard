namespace mspdashboard.Identity.Entities;

public class RbacAuditEvent : BaseTenantEntity {
    public Guid? ActorUserId { get; set; }
    public string? ActorEmail { get; set; }
    public string Action { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public Guid? TargetId { get; set; }
    public string Detail { get; set; } = string.Empty;
}

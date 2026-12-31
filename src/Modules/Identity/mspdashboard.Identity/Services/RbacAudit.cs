using mspdashboard.Identity.Data;
using mspdashboard.Identity.Entities;

namespace mspdashboard.Identity.Services;

internal static class RbacAudit {
    public static void Write(
        IdentityDbContext db,
        Guid tenantId,
        Guid? actorUserId,
        string? actorEmail,
        string action,
        string targetType,
        Guid? targetId,
        string detail) {
        db.RbacAuditEvents.Add(new RbacAuditEvent {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ActorUserId = actorUserId,
            ActorEmail = actorEmail,
            Action = action,
            TargetType = targetType,
            TargetId = targetId,
            Detail = detail.Length > 2000 ? detail[..2000] : detail
        });
    }
}

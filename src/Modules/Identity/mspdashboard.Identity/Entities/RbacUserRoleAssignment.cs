namespace mspdashboard.Identity.Entities;

public class RbacUserRoleAssignment : BaseTenantEntity {
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public Guid? ClientId { get; set; }

    public RbacRole? Role { get; set; }
    public ApplicationUser? User { get; set; }
}

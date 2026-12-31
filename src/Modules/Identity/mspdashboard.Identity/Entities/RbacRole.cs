namespace mspdashboard.Identity.Entities;

public class RbacRole : BaseTenantEntity {
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsSystem { get; set; }
    public string? SystemKey { get; set; }

    public ICollection<RbacRolePermission> Permissions { get; set; } = new List<RbacRolePermission>();
    public ICollection<RbacUserRoleAssignment> Assignments { get; set; } = new List<RbacUserRoleAssignment>();
}

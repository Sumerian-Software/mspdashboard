namespace mspdashboard.Identity.Entities;

public class RbacRolePermission {
    public Guid RoleId { get; set; }
    public string Permission { get; set; } = string.Empty;

    public RbacRole? Role { get; set; }
}

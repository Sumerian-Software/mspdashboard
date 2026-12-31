using Microsoft.AspNetCore.Authorization;

namespace mspdashboard.Identity.Authorization;

public sealed class PermissionRequirement : IAuthorizationRequirement {
    public PermissionRequirement(string permission) {
        Permission = permission;
    }

    public string Permission { get; }
}

public sealed class AnyPermissionRequirement : IAuthorizationRequirement {
    public AnyPermissionRequirement(IReadOnlyList<string> permissions) {
        Permissions = permissions;
    }

    public IReadOnlyList<string> Permissions { get; }
}

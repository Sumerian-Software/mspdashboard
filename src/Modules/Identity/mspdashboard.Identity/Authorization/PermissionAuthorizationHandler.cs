using Microsoft.AspNetCore.Authorization;
using mspdashboard.Identity.Contracts;

namespace mspdashboard.Identity.Authorization;

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement> {
    private readonly IPermissionChecker _permissions;

    public PermissionAuthorizationHandler(IPermissionChecker permissions) {
        _permissions = permissions;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement) {
        if (context.User.Identity?.IsAuthenticated != true) {
            return;
        }

        if (await _permissions.HasPermissionAsync(context.User, requirement.Permission)) {
            context.Succeed(requirement);
        }
    }
}

public sealed class AnyPermissionAuthorizationHandler : AuthorizationHandler<AnyPermissionRequirement> {
    private readonly IPermissionChecker _permissions;

    public AnyPermissionAuthorizationHandler(IPermissionChecker permissions) {
        _permissions = permissions;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AnyPermissionRequirement requirement) {
        if (context.User.Identity?.IsAuthenticated != true) {
            return;
        }

        foreach (var permission in requirement.Permissions) {
            if (await _permissions.HasPermissionAsync(context.User, permission)) {
                context.Succeed(requirement);
                return;
            }
        }
    }
}

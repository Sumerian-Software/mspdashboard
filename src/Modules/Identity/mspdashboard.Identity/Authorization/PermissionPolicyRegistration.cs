using Microsoft.AspNetCore.Authorization;
using mspdashboard.Shared;

namespace mspdashboard.Identity.Authorization;

public static class PermissionPolicyRegistration {
    public static void AddPermissionPolicies(this AuthorizationOptions options) {
        foreach (var permission in Permissions.Catalog) {
            var key = permission.Key;
            options.AddPolicy(PermissionPolicies.For(key), policy => {
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(new PermissionRequirement(key));
            });
        }

        options.AddPolicy(
            PermissionPolicies.Any(Permissions.BillingManage, Permissions.IntegrationsManage),
            policy => {
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(new AnyPermissionRequirement([
                    Permissions.BillingManage,
                    Permissions.IntegrationsManage
                ]));
            });

        options.AddPolicy(
            PermissionPolicies.Any(Permissions.BillingRead, Permissions.ToolsRead, Permissions.IntegrationsManage),
            policy => {
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(new AnyPermissionRequirement([
                    Permissions.BillingRead,
                    Permissions.ToolsRead,
                    Permissions.IntegrationsManage
                ]));
            });

        options.AddPolicy(
            PermissionPolicies.Any(Permissions.UsersRead, Permissions.UsersManage),
            policy => {
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(new AnyPermissionRequirement([
                    Permissions.UsersRead,
                    Permissions.UsersManage
                ]));
            });

        options.AddPolicy(
            PermissionPolicies.Any(Permissions.UsersManage, Permissions.RolesManage),
            policy => {
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(new AnyPermissionRequirement([
                    Permissions.UsersManage,
                    Permissions.RolesManage
                ]));
            });

        options.AddPolicy(
            PermissionPolicies.Any(Permissions.ToolsRead, Permissions.IntegrationsManage),
            policy => {
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(new AnyPermissionRequirement([
                    Permissions.ToolsRead,
                    Permissions.IntegrationsManage
                ]));
            });
    }
}

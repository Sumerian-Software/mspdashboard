namespace mspdashboard.Shared;

/// <summary>
/// Tenant permission keys and the default role catalog. Shared so the Blazor client
/// can hide navigation without referencing the Identity module.
/// </summary>
public static class Permissions {
    public const string OverviewRead = "overview.read";
    public const string ToolsRead = "tools.read";
    public const string InventoryRead = "inventory.read";
    public const string PeopleRead = "people.read";
    public const string GapsRead = "gaps.read";
    public const string ThreatsRead = "threats.read";
    public const string ClientsRead = "clients.read";
    public const string ClientsManage = "clients.manage";
    public const string IntegrationsManage = "integrations.manage";
    public const string SsoManage = "sso.manage";
    public const string UsersRead = "users.read";
    public const string UsersManage = "users.manage";
    public const string RolesManage = "roles.manage";
    public const string BillingRead = "billing.read";
    public const string BillingManage = "billing.manage";
    public const string AuditRead = "audit.read";

    public const string ClaimType = "permission";

    public static readonly IReadOnlyList<PermissionDefinition> Catalog = [
        new(OverviewRead, "Overview", "View the estate overview.", true),
        new(ToolsRead, "Tools", "View the tool catalog and connection status.", true),
        new(InventoryRead, "Inventory", "View stored inventory snapshots.", true),
        new(PeopleRead, "People", "View stored people snapshots.", true),
        new(GapsRead, "Gaps", "View device gaps.", true),
        new(ThreatsRead, "Threats", "View public threats matched to the estate.", true),
        new(ClientsRead, "Clients", "View mapped clients and use the client selector.", true),
        new(ClientsManage, "Manage clients", "Map clients and manage client Microsoft tenants.", false),
        new(IntegrationsManage, "Manage integrations", "Save vendor credentials, check, sync, and read raw records.", false),
        new(SsoManage, "Manage SSO", "Configure tenant SSO providers.", false),
        new(UsersRead, "View users", "List tenant users and their roles.", false),
        new(UsersManage, "Manage users", "Create users, update users, and assign roles.", false),
        new(RolesManage, "Manage roles", "Create, edit, and delete roles.", false),
        new(BillingRead, "View billing", "View QuickBooks connection status.", false),
        new(BillingManage, "Manage billing", "Configure, check, and sync QuickBooks.", false),
        new(AuditRead, "View access audit", "Read the role and permission audit log.", false)
    ];

    public static readonly IReadOnlySet<string> AllKeys =
        Catalog.Select(item => item.Key).ToHashSet(StringComparer.Ordinal);

    public static readonly IReadOnlySet<string> ClientScopeableKeys =
        Catalog.Where(item => item.ClientScopeable).Select(item => item.Key).ToHashSet(StringComparer.Ordinal);

    public static bool IsKnown(string? permission) =>
        !string.IsNullOrWhiteSpace(permission) && AllKeys.Contains(permission);

    public static bool IsClientScopeable(string permission) =>
        ClientScopeableKeys.Contains(permission);
}

public sealed record PermissionDefinition(
    string Key,
    string DisplayName,
    string Description,
    bool ClientScopeable);

public static class PermissionPolicies {
    public const string Prefix = "perm:";
    public const string AnyPrefix = "perm-any:";

    public static string For(string permission) => Prefix + permission;

    public static string Any(params string[] permissions) =>
        AnyPrefix + string.Join("|", permissions);
}

public static class DefaultRoles {
    public const string Owner = "owner";
    public const string Admin = "admin";
    public const string Technician = "technician";
    public const string ReadOnly = "readonly";
    public const string Billing = "billing";

    private static readonly string[] ReadEstate = [
        Permissions.OverviewRead,
        Permissions.ToolsRead,
        Permissions.InventoryRead,
        Permissions.PeopleRead,
        Permissions.GapsRead,
        Permissions.ThreatsRead,
        Permissions.ClientsRead
    ];

    public static readonly IReadOnlyList<DefaultRoleDefinition> All = [
        new(Owner, "Owner", "Full control of the tenant, including assigning Owner.", true, [.. Permissions.Catalog.Select(p => p.Key)]),
        new(Admin, "Admin", "Manage the tenant, users, roles, integrations, and billing.", true, [.. Permissions.Catalog.Select(p => p.Key)]),
        new(Technician, "Technician", "Read estate data for support work.", true, [.. ReadEstate]),
        new(ReadOnly, "Read-only", "Read estate data.", true, [.. ReadEstate]),
        new(Billing, "Billing", "View the estate overview and manage QuickBooks.", true, [
            Permissions.OverviewRead,
            Permissions.ToolsRead,
            Permissions.ClientsRead,
            Permissions.BillingRead,
            Permissions.BillingManage
        ])
    ];
}

public sealed record DefaultRoleDefinition(
    string Key,
    string Name,
    string Description,
    bool IsSystem,
    IReadOnlyList<string> Permissions);

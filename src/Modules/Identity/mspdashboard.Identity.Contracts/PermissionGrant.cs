namespace mspdashboard.Identity.Contracts;

/// <summary>
/// Effective grant for one permission. AllClients is true when a tenant-wide assignment
/// grants the permission. Otherwise ClientIds lists the mapped estate clients in scope.
/// </summary>
public sealed record PermissionGrant(
    bool Allowed,
    bool AllClients,
    IReadOnlyList<Guid> ClientIds) {
    public static PermissionGrant Denied { get; } = new(false, false, []);

    public static PermissionGrant TenantWide { get; } = new(true, true, []);

    public bool AllowsClient(Guid clientId) =>
        Allowed && (AllClients || ClientIds.Contains(clientId));
}

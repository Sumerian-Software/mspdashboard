namespace mspdashboard.Identity.Contracts;

/// <summary>
/// Seeds default roles and migrates existing users. The host calls this after migrations.
/// </summary>
public interface IRbacBootstrap {
    Task EnsureTenantAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task MigrateTenantUsersAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task AssignSystemRoleAsync(
        Guid tenantId,
        Guid userId,
        string roleKey,
        CancellationToken cancellationToken = default);

    Task<bool> HasAnyAssignmentAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken cancellationToken = default);
}

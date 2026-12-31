using System.Security.Claims;

namespace mspdashboard.Identity.Contracts;

/// <summary>
/// Live permission checks for the current tenant. Callers must not query Identity tables.
/// </summary>
public interface IPermissionChecker {
    Task<bool> HasPermissionAsync(
        ClaimsPrincipal principal,
        string permission,
        CancellationToken cancellationToken = default);

    Task<PermissionGrant> GetGrantAsync(
        ClaimsPrincipal principal,
        string permission,
        CancellationToken cancellationToken = default);

    Task<EffectiveAccess> GetEffectiveAccessAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}

public sealed record EffectiveAccess(
    IReadOnlyList<string> Permissions,
    bool AllClients,
    IReadOnlyList<Guid> ClientIds);

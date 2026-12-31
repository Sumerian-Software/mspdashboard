using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Entities;
using mspdashboard.Shared;

namespace mspdashboard.Identity.Services;

public sealed class PermissionChecker : IPermissionChecker {
    private readonly IdentityDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantContext _tenantContext;
    private Dictionary<string, PermissionGrant>? _cache;
    private Guid? _cachedUserId;

    public PermissionChecker(
        IdentityDbContext db,
        UserManager<ApplicationUser> userManager,
        ITenantContext tenantContext) {
        _db = db;
        _userManager = userManager;
        _tenantContext = tenantContext;
    }

    public async Task<bool> HasPermissionAsync(
        ClaimsPrincipal principal,
        string permission,
        CancellationToken cancellationToken = default) {
        var grant = await GetGrantAsync(principal, permission, cancellationToken);
        return grant.Allowed;
    }

    public async Task<PermissionGrant> GetGrantAsync(
        ClaimsPrincipal principal,
        string permission,
        CancellationToken cancellationToken = default) {
        if (!Permissions.IsKnown(permission)) {
            return PermissionGrant.Denied;
        }

        var grants = await LoadGrantsAsync(principal, cancellationToken);
        return grants.TryGetValue(permission, out var grant) ? grant : PermissionGrant.Denied;
    }

    public async Task<EffectiveAccess> GetEffectiveAccessAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default) {
        var grants = await LoadGrantsAsync(principal, cancellationToken);
        var permissions = grants.Where(pair => pair.Value.Allowed).Select(pair => pair.Key).OrderBy(k => k).ToList();

        // Client selector uses clients.read when present; otherwise any client-scopeable grant.
        if (grants.TryGetValue(Permissions.ClientsRead, out var clientsRead) && clientsRead.Allowed) {
            return new EffectiveAccess(permissions, clientsRead.AllClients, clientsRead.ClientIds);
        }

        var anyScopeable = grants
            .Where(pair => pair.Value.Allowed && Permissions.IsClientScopeable(pair.Key))
            .Select(pair => pair.Value)
            .ToList();
        if (anyScopeable.Count == 0) {
            return new EffectiveAccess(permissions, true, []);
        }

        if (anyScopeable.Any(g => g.AllClients)) {
            return new EffectiveAccess(permissions, true, []);
        }

        var clientIds = anyScopeable.SelectMany(g => g.ClientIds).Distinct().ToList();
        return new EffectiveAccess(permissions, false, clientIds);
    }

    private async Task<Dictionary<string, PermissionGrant>> LoadGrantsAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken) {
        var userIdValue = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdValue, out var userId)) {
            return [];
        }

        if (_cache is not null && _cachedUserId == userId) {
            return _cache;
        }

        var user = await _userManager.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || !user.IsActive) {
            _cache = [];
            _cachedUserId = userId;
            return _cache;
        }

        // Wolverine handlers can run in a nested scope whose tenant context was
        // never set by middleware. Fall back to the signed-in user's tenant.
        if (!_tenantContext.TenantId.HasValue) {
            _tenantContext.SetTenant(user.TenantId, _tenantContext.Subdomain ?? string.Empty);
        } else if (user.TenantId != _tenantContext.TenantId.Value) {
            _cache = [];
            _cachedUserId = userId;
            return _cache;
        }

        var tenantId = user.TenantId;
        var assignments = await _db.RbacUserRoleAssignments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && a.UserId == userId)
            .Select(a => new { a.RoleId, a.ClientId })
            .ToListAsync(cancellationToken);

        if (assignments.Count == 0) {
            _cache = [];
            _cachedUserId = userId;
            return _cache;
        }

        var roleIds = assignments.Select(a => a.RoleId).Distinct().ToList();
        var rolePermissions = await _db.RbacRolePermissions
            .AsNoTracking()
            .Where(p => roleIds.Contains(p.RoleId))
            .ToListAsync(cancellationToken);

        var permissionsByRole = rolePermissions
            .GroupBy(p => p.RoleId)
            .ToDictionary(g => g.Key, g => g.Select(p => p.Permission).ToHashSet(StringComparer.Ordinal));

        var grants = new Dictionary<string, PermissionGrant>(StringComparer.Ordinal);
        foreach (var permission in Permissions.AllKeys) {
            var tenantWide = false;
            var clientIds = new HashSet<Guid>();
            var scopeable = Permissions.IsClientScopeable(permission);

            foreach (var assignment in assignments) {
                if (!permissionsByRole.TryGetValue(assignment.RoleId, out var keys) ||
                    !keys.Contains(permission)) {
                    continue;
                }

                if (assignment.ClientId is null) {
                    tenantWide = true;
                    break;
                }

                if (scopeable) {
                    clientIds.Add(assignment.ClientId.Value);
                }
            }

            if (tenantWide) {
                grants[permission] = PermissionGrant.TenantWide;
            } else if (clientIds.Count > 0) {
                grants[permission] = new PermissionGrant(true, false, clientIds.ToList());
            }
        }

        _cache = grants;
        _cachedUserId = userId;
        return _cache;
    }
}

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Entities;
using mspdashboard.Shared;

namespace mspdashboard.Identity.Services;

public sealed class RbacBootstrap : IRbacBootstrap {
    private readonly IdentityDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantContext _tenantContext;

    public RbacBootstrap(
        IdentityDbContext db,
        UserManager<ApplicationUser> userManager,
        ITenantContext tenantContext) {
        _db = db;
        _userManager = userManager;
        _tenantContext = tenantContext;
    }

    public async Task EnsureTenantAsync(Guid tenantId, CancellationToken cancellationToken = default) {
        _tenantContext.SetTenant(tenantId, _tenantContext.Subdomain ?? string.Empty);

        var existing = await _db.RbacRoles
            .IgnoreQueryFilters()
            .Include(r => r.Permissions)
            .Where(r => r.TenantId == tenantId)
            .ToListAsync(cancellationToken);

        foreach (var definition in DefaultRoles.All) {
            var role = existing.FirstOrDefault(r =>
                string.Equals(r.SystemKey, definition.Key, StringComparison.OrdinalIgnoreCase));
            if (role is null) {
                role = new RbacRole {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Name = definition.Name,
                    Description = definition.Description,
                    IsSystem = true,
                    SystemKey = definition.Key
                };
                _db.RbacRoles.Add(role);
                foreach (var permission in definition.Permissions) {
                    role.Permissions.Add(new RbacRolePermission {
                        RoleId = role.Id,
                        Permission = permission
                    });
                }

                existing.Add(role);
                continue;
            }

            if (string.Equals(definition.Key, DefaultRoles.Owner, StringComparison.OrdinalIgnoreCase)) {
                var current = role.Permissions.Select(p => p.Permission).ToHashSet(StringComparer.Ordinal);
                foreach (var permission in Permissions.AllKeys) {
                    if (current.Contains(permission)) {
                        continue;
                    }

                    _db.RbacRolePermissions.Add(new RbacRolePermission {
                        RoleId = role.Id,
                        Permission = permission
                    });
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task AssignSystemRoleAsync(
        Guid tenantId,
        Guid userId,
        string roleKey,
        CancellationToken cancellationToken = default) {
        await EnsureTenantAsync(tenantId, cancellationToken);
        var role = await _db.RbacRoles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                r => r.TenantId == tenantId && r.SystemKey == roleKey,
                cancellationToken);
        if (role is null) {
            throw new InvalidOperationException($"System role '{roleKey}' is missing for tenant {tenantId}.");
        }

        var exists = await _db.RbacUserRoleAssignments.IgnoreQueryFilters()
            .AnyAsync(
                a => a.TenantId == tenantId && a.UserId == userId && a.RoleId == role.Id && a.ClientId == null,
                cancellationToken);
        if (exists) {
            return;
        }

        _db.RbacUserRoleAssignments.Add(new RbacUserRoleAssignment {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = userId,
            RoleId = role.Id,
            ClientId = null
        });
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task MigrateTenantUsersAsync(Guid tenantId, CancellationToken cancellationToken = default) {
        await EnsureTenantAsync(tenantId, cancellationToken);

        var owner = await _db.RbacRoles.IgnoreQueryFilters()
            .FirstAsync(r => r.TenantId == tenantId && r.SystemKey == DefaultRoles.Owner, cancellationToken);
        var readOnly = await _db.RbacRoles.IgnoreQueryFilters()
            .FirstAsync(r => r.TenantId == tenantId && r.SystemKey == DefaultRoles.ReadOnly, cancellationToken);

        var users = await _userManager.Users.IgnoreQueryFilters()
            .Where(u => u.TenantId == tenantId)
            .ToListAsync(cancellationToken);

        foreach (var user in users) {
            var assignments = await _db.RbacUserRoleAssignments.IgnoreQueryFilters()
                .Where(a => a.TenantId == tenantId && a.UserId == user.Id)
                .ToListAsync(cancellationToken);
            var roles = await _userManager.GetRolesAsync(user);
            var isLegacyAdmin = roles.Contains(AppRoles.TenantAdmin);

            if (isLegacyAdmin && assignments.All(a => a.RoleId != owner.Id)) {
                _db.RbacUserRoleAssignments.Add(new RbacUserRoleAssignment {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    UserId = user.Id,
                    RoleId = owner.Id,
                    ClientId = null
                });
                RbacAudit.Write(
                    _db,
                    tenantId,
                    null,
                    "system",
                    "user.migrate",
                    "user",
                    user.Id,
                    $"Mapped legacy TenantAdmin {user.Email} to Owner.");
                continue;
            }

            if (assignments.Count == 0) {
                _db.RbacUserRoleAssignments.Add(new RbacUserRoleAssignment {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    UserId = user.Id,
                    RoleId = readOnly.Id,
                    ClientId = null
                });
                RbacAudit.Write(
                    _db,
                    tenantId,
                    null,
                    "system",
                    "user.migrate",
                    "user",
                    user.Id,
                    $"Assigned Read-only to {user.Email} because the user had no RBAC role.");
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> HasAnyAssignmentAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken cancellationToken = default) {
        return _db.RbacUserRoleAssignments.IgnoreQueryFilters()
            .AnyAsync(a => a.TenantId == tenantId && a.UserId == userId, cancellationToken);
    }
}

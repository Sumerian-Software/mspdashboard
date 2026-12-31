using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Entities;
using mspdashboard.Identity.Features.Rbac;
using mspdashboard.Shared;

namespace mspdashboard.Identity.Services;

public sealed class RbacAdminService : IRbacAdminService {
    private readonly IdentityDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantContext _tenantContext;
    private readonly ITenantContextAccessor _tenantAccessor;
    private readonly IAuthEmailService _authEmail;

    public RbacAdminService(
        IdentityDbContext db,
        UserManager<ApplicationUser> userManager,
        ITenantContext tenantContext,
        ITenantContextAccessor tenantAccessor,
        IAuthEmailService authEmail) {
        _db = db;
        _userManager = userManager;
        _tenantContext = tenantContext;
        _tenantAccessor = tenantAccessor;
        _authEmail = authEmail;
    }

    public bool HasTenantContext => _tenantAccessor.EnsureResolved() && _tenantContext.TenantId.HasValue;

    public IReadOnlyList<PermissionCatalogItemDto> ListCatalog() {
        return Permissions.Catalog
            .Select(item => new PermissionCatalogItemDto(
                item.Key, item.DisplayName, item.Description, item.ClientScopeable))
            .ToList();
    }

    public async Task<IReadOnlyList<RoleDto>> ListRolesAsync(CancellationToken cancellationToken) {
        var roles = await _db.RbacRoles
            .AsNoTracking()
            .Include(r => r.Permissions)
            .OrderByDescending(r => r.IsSystem)
            .ThenBy(r => r.Name)
            .ToListAsync(cancellationToken);
        var counts = await _db.RbacUserRoleAssignments
            .AsNoTracking()
            .GroupBy(a => a.RoleId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var countMap = counts.ToDictionary(x => x.Key, x => x.Count);
        return roles.Select(role => ToRoleDto(role, countMap.GetValueOrDefault(role.Id))).ToList();
    }

    public async Task<(RoleDto? Role, string? Error)> CreateRoleAsync(
        ClaimsPrincipal actor,
        CreateRoleRequest request,
        CancellationToken cancellationToken) {
        var name = request.Name.Trim();
        if (name.Length is < 2 or > 100) {
            return (null, "Role name must be between 2 and 100 characters.");
        }

        var permissions = NormalizePermissions(request.Permissions, out var permissionError);
        if (permissionError is not null) {
            return (null, permissionError);
        }

        var tenantId = _tenantContext.TenantId!.Value;
        if (await _db.RbacRoles.AnyAsync(r => r.Name == name, cancellationToken)) {
            return (null, "A role with that name already exists.");
        }

        var role = new RbacRole {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = name,
            Description = TrimTo(request.Description, 400),
            IsSystem = false
        };
        foreach (var permission in permissions) {
            role.Permissions.Add(new RbacRolePermission { RoleId = role.Id, Permission = permission });
        }

        _db.RbacRoles.Add(role);
        await WriteAuditAsync(actor, tenantId, "role.create", "role", role.Id,
            $"Created role {role.Name} with {permissions.Count} permissions.", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return (ToRoleDto(role, 0), null);
    }

    public async Task<(RoleDto? Role, string? Error)> UpdateRoleAsync(
        ClaimsPrincipal actor,
        Guid roleId,
        UpdateRoleRequest request,
        CancellationToken cancellationToken) {
        var role = await _db.RbacRoles.Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Id == roleId, cancellationToken);
        if (role is null) {
            return (null, "Role was not found.");
        }

        if (string.Equals(role.SystemKey, DefaultRoles.Owner, StringComparison.OrdinalIgnoreCase)) {
            return (null, "The Owner role cannot be changed.");
        }

        var name = request.Name.Trim();
        if (name.Length is < 2 or > 100) {
            return (null, "Role name must be between 2 and 100 characters.");
        }

        if (role.IsSystem && !string.Equals(role.Name, name, StringComparison.Ordinal)) {
            return (null, "System role names cannot be changed.");
        }

        var permissions = NormalizePermissions(request.Permissions, out var permissionError);
        if (permissionError is not null) {
            return (null, permissionError);
        }

        if (await _db.RbacRoles.AnyAsync(r => r.Id != roleId && r.Name == name, cancellationToken)) {
            return (null, "A role with that name already exists.");
        }

        role.Name = name;
        role.Description = TrimTo(request.Description, 400);
        _db.RbacRolePermissions.RemoveRange(role.Permissions);
        role.Permissions.Clear();
        foreach (var permission in permissions) {
            role.Permissions.Add(new RbacRolePermission { RoleId = role.Id, Permission = permission });
        }

        var tenantId = _tenantContext.TenantId!.Value;
        await WriteAuditAsync(actor, tenantId, "role.update", "role", role.Id,
            $"Updated role {role.Name} to {permissions.Count} permissions.", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        var count = await _db.RbacUserRoleAssignments.CountAsync(a => a.RoleId == role.Id, cancellationToken);
        return (ToRoleDto(role, count), null);
    }

    public async Task<string?> DeleteRoleAsync(
        ClaimsPrincipal actor,
        Guid roleId,
        CancellationToken cancellationToken) {
        var role = await _db.RbacRoles.FirstOrDefaultAsync(r => r.Id == roleId, cancellationToken);
        if (role is null) {
            return "Role was not found.";
        }

        if (role.IsSystem) {
            return "System roles cannot be deleted.";
        }

        if (await _db.RbacUserRoleAssignments.AnyAsync(a => a.RoleId == roleId, cancellationToken)) {
            return "Remove every assignment of this role before deleting it.";
        }

        var tenantId = _tenantContext.TenantId!.Value;
        _db.RbacRoles.Remove(role);
        await WriteAuditAsync(actor, tenantId, "role.delete", "role", role.Id,
            $"Deleted role {role.Name}.", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return null;
    }

    public async Task<IReadOnlyList<UserDto>> ListUsersAsync(CancellationToken cancellationToken) {
        var users = await _userManager.Users
            .AsNoTracking()
            .OrderBy(u => u.Email)
            .ToListAsync(cancellationToken);
        var assignments = await LoadAssignmentDtosAsync(cancellationToken);
        return users.Select(user => ToUserDto(user, assignments.GetValueOrDefault(user.Id) ?? [])).ToList();
    }

    public async Task<(UserDto? User, string? Error)> CreateUserAsync(
        ClaimsPrincipal actor,
        CreateUserRequest request,
        CancellationToken cancellationToken) {
        var email = request.Email.Trim();
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) {
            return (null, "A valid email is required.");
        }

        var tenantId = _tenantContext.TenantId!.Value;
        var existing = await _userManager.Users
            .FirstOrDefaultAsync(u => u.NormalizedEmail == _userManager.NormalizeEmail(email), cancellationToken);
        if (existing is not null) {
            return (null, "A user with that email already exists.");
        }

        var user = new ApplicationUser {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            TenantId = tenantId,
            FirstName = TrimTo(request.FirstName, 100),
            LastName = TrimTo(request.LastName, 100),
            IsActive = true
        };
        var created = await _userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded) {
            return (null, string.Join(" ", created.Errors.Select(e => e.Description)));
        }

        var assignmentError = await ReplaceAssignmentsCoreAsync(
            actor, user, request.Assignments ?? [], cancellationToken, creating: true);
        if (assignmentError is not null) {
            await _userManager.DeleteAsync(user);
            return (null, assignmentError);
        }

        await WriteAuditAsync(actor, tenantId, "user.create", "user", user.Id,
            $"Created user {email}.", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        await _authEmail.SendInviteAsync(user, cancellationToken);
        var assignments = await LoadAssignmentDtosAsync(cancellationToken);
        return (ToUserDto(user, assignments.GetValueOrDefault(user.Id) ?? []), null);
    }

    public async Task<(UserDto? User, string? Error)> UpdateUserAsync(
        ClaimsPrincipal actor,
        Guid userId,
        UpdateUserRequest request,
        CancellationToken cancellationToken) {
        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) {
            return (null, "User was not found.");
        }

        var actorId = ActorId(actor);
        if (actorId == user.Id && !request.IsActive) {
            return (null, "You cannot deactivate your own account.");
        }

        if (!request.IsActive && await IsLastActiveOwnerAsync(user.Id, cancellationToken)) {
            return (null, "The last active Owner cannot be deactivated.");
        }

        user.FirstName = TrimTo(request.FirstName, 100);
        user.LastName = TrimTo(request.LastName, 100);
        user.IsActive = request.IsActive;
        var updated = await _userManager.UpdateAsync(user);
        if (!updated.Succeeded) {
            return (null, string.Join(" ", updated.Errors.Select(e => e.Description)));
        }

        var tenantId = _tenantContext.TenantId!.Value;
        await WriteAuditAsync(actor, tenantId, "user.update", "user", user.Id,
            $"Updated user {user.Email}; active={user.IsActive}.", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        var assignments = await LoadAssignmentDtosAsync(cancellationToken);
        return (ToUserDto(user, assignments.GetValueOrDefault(user.Id) ?? []), null);
    }

    public async Task<(UserDto? User, string? Error)> SetAssignmentsAsync(
        ClaimsPrincipal actor,
        Guid userId,
        SetUserAssignmentsRequest request,
        CancellationToken cancellationToken) {
        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) {
            return (null, "User was not found.");
        }

        var error = await ReplaceAssignmentsCoreAsync(actor, user, request.Assignments, cancellationToken, creating: false);
        if (error is not null) {
            return (null, error);
        }

        var tenantId = _tenantContext.TenantId!.Value;
        await WriteAuditAsync(actor, tenantId, "user.assignments", "user", user.Id,
            $"Replaced role assignments for {user.Email}.", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        var assignments = await LoadAssignmentDtosAsync(cancellationToken);
        return (ToUserDto(user, assignments.GetValueOrDefault(user.Id) ?? []), null);
    }

    public async Task<IReadOnlyList<AuditEventDto>> ListAuditAsync(CancellationToken cancellationToken) {
        return await _db.RbacAuditEvents
            .AsNoTracking()
            .OrderByDescending(e => e.CreatedAt)
            .Take(200)
            .Select(e => new AuditEventDto(
                e.Id, e.CreatedAt, e.ActorUserId, e.ActorEmail, e.Action, e.TargetType, e.TargetId, e.Detail))
            .ToListAsync(cancellationToken);
    }

    private async Task<string?> ReplaceAssignmentsCoreAsync(
        ClaimsPrincipal actor,
        ApplicationUser user,
        IReadOnlyList<AssignmentInput> inputs,
        CancellationToken cancellationToken,
        bool creating) {
        var tenantId = _tenantContext.TenantId!.Value;
        var distinct = inputs
            .GroupBy(i => (i.RoleId, i.ClientId))
            .Select(g => g.First())
            .ToList();

        if (distinct.Count == 0) {
            return "Assign at least one role.";
        }

        var roleIds = distinct.Select(i => i.RoleId).Distinct().ToList();
        var roles = await _db.RbacRoles.Where(r => roleIds.Contains(r.Id)).ToListAsync(cancellationToken);
        if (roles.Count != roleIds.Count) {
            return "One or more roles were not found.";
        }

        var actorIsOwner = await ActorIsOwnerAsync(actor, cancellationToken);
        var assigningOwner = roles.Any(r =>
            string.Equals(r.SystemKey, DefaultRoles.Owner, StringComparison.OrdinalIgnoreCase));
        if (assigningOwner && distinct.Any(i =>
                roles.Any(r => r.Id == i.RoleId &&
                               string.Equals(r.SystemKey, DefaultRoles.Owner, StringComparison.OrdinalIgnoreCase) &&
                               i.ClientId is not null))) {
            return "Owner must be assigned tenant-wide.";
        }

        var current = creating
            ? []
            : await _db.RbacUserRoleAssignments.Where(a => a.UserId == user.Id).ToListAsync(cancellationToken);
        var currentlyOwner = await UserIsOwnerAsync(user.Id, cancellationToken);
        if ((currentlyOwner || assigningOwner) && !actorIsOwner) {
            return "Only an Owner can assign or remove the Owner role.";
        }

        if (currentlyOwner && !assigningOwner && await IsLastActiveOwnerAsync(user.Id, cancellationToken)) {
            return "The last active Owner cannot lose the Owner role.";
        }

        if (!creating) {
            _db.RbacUserRoleAssignments.RemoveRange(current);
        }

        foreach (var input in distinct) {
            _db.RbacUserRoleAssignments.Add(new RbacUserRoleAssignment {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                UserId = user.Id,
                RoleId = input.RoleId,
                ClientId = input.ClientId
            });
        }

        return null;
    }

    private async Task<bool> ActorIsOwnerAsync(ClaimsPrincipal actor, CancellationToken cancellationToken) {
        var actorId = ActorId(actor);
        return actorId.HasValue && await UserIsOwnerAsync(actorId.Value, cancellationToken);
    }

    private async Task<bool> UserIsOwnerAsync(Guid userId, CancellationToken cancellationToken) {
        return await _db.RbacUserRoleAssignments
            .AnyAsync(a => a.UserId == userId && a.ClientId == null &&
                           a.Role!.SystemKey == DefaultRoles.Owner, cancellationToken);
    }

    private async Task<bool> IsLastActiveOwnerAsync(Guid userId, CancellationToken cancellationToken) {
        if (!await UserIsOwnerAsync(userId, cancellationToken)) {
            return false;
        }

        var ownerRoleId = await _db.RbacRoles
            .Where(r => r.SystemKey == DefaultRoles.Owner)
            .Select(r => r.Id)
            .FirstAsync(cancellationToken);
        var ownerUserIds = await _db.RbacUserRoleAssignments
            .Where(a => a.RoleId == ownerRoleId && a.ClientId == null)
            .Select(a => a.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var activeOwners = await _userManager.Users
            .CountAsync(u => ownerUserIds.Contains(u.Id) && u.IsActive, cancellationToken);
        return activeOwners <= 1;
    }

    private async Task<Dictionary<Guid, List<UserAssignmentDto>>> LoadAssignmentDtosAsync(
        CancellationToken cancellationToken) {
        var rows = await _db.RbacUserRoleAssignments
            .AsNoTracking()
            .Include(a => a.Role)
            .ToListAsync(cancellationToken);
        return rows
            .GroupBy(a => a.UserId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(a => new UserAssignmentDto(
                    a.RoleId,
                    a.Role?.Name ?? string.Empty,
                    a.Role?.SystemKey,
                    a.ClientId)).ToList());
    }

    private async Task WriteAuditAsync(
        ClaimsPrincipal actor,
        Guid tenantId,
        string action,
        string targetType,
        Guid? targetId,
        string detail,
        CancellationToken cancellationToken) {
        var actorId = ActorId(actor);
        string? email = actor.FindFirstValue(ClaimTypes.Email);
        if (actorId.HasValue && string.IsNullOrWhiteSpace(email)) {
            var user = await _userManager.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.Id == actorId.Value, cancellationToken);
            email = user?.Email;
        }

        RbacAudit.Write(_db, tenantId, actorId, email, action, targetType, targetId, detail);
    }

    private static List<string> NormalizePermissions(IReadOnlyList<string>? permissions, out string? error) {
        error = null;
        var list = (permissions ?? [])
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (list.Any(p => !Permissions.IsKnown(p))) {
            error = "One or more permissions are not in the catalog.";
            return [];
        }

        return list;
    }

    private static RoleDto ToRoleDto(RbacRole role, int assignmentCount) {
        return new RoleDto(
            role.Id,
            role.Name,
            role.Description,
            role.IsSystem,
            role.SystemKey,
            role.Permissions.Select(p => p.Permission).OrderBy(p => p).ToList(),
            assignmentCount);
    }

    private static UserDto ToUserDto(ApplicationUser user, IReadOnlyList<UserAssignmentDto> assignments) {
        return new UserDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FirstName,
            user.LastName,
            user.IsActive,
            assignments);
    }

    private static Guid? ActorId(ClaimsPrincipal actor) {
        return Guid.TryParse(actor.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    }

    private static string? TrimTo(string? value, int max) {
        if (string.IsNullOrWhiteSpace(value)) {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}

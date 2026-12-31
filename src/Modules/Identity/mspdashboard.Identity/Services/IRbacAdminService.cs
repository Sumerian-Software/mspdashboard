using System.Security.Claims;
using mspdashboard.Identity.Features.Rbac;

namespace mspdashboard.Identity.Services;

public interface IRbacAdminService {
    bool HasTenantContext { get; }

    IReadOnlyList<PermissionCatalogItemDto> ListCatalog();

    Task<IReadOnlyList<RoleDto>> ListRolesAsync(CancellationToken cancellationToken);

    Task<(RoleDto? Role, string? Error)> CreateRoleAsync(
        ClaimsPrincipal actor,
        CreateRoleRequest request,
        CancellationToken cancellationToken);

    Task<(RoleDto? Role, string? Error)> UpdateRoleAsync(
        ClaimsPrincipal actor,
        Guid roleId,
        UpdateRoleRequest request,
        CancellationToken cancellationToken);

    Task<string?> DeleteRoleAsync(ClaimsPrincipal actor, Guid roleId, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserDto>> ListUsersAsync(CancellationToken cancellationToken);

    Task<(UserDto? User, string? Error)> CreateUserAsync(
        ClaimsPrincipal actor,
        CreateUserRequest request,
        CancellationToken cancellationToken);

    Task<(UserDto? User, string? Error)> UpdateUserAsync(
        ClaimsPrincipal actor,
        Guid userId,
        UpdateUserRequest request,
        CancellationToken cancellationToken);

    Task<(UserDto? User, string? Error)> SetAssignmentsAsync(
        ClaimsPrincipal actor,
        Guid userId,
        SetUserAssignmentsRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AuditEventDto>> ListAuditAsync(CancellationToken cancellationToken);
}

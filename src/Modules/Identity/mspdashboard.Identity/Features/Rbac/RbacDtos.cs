namespace mspdashboard.Identity.Features.Rbac;

public sealed record PermissionCatalogItemDto(
    string Key,
    string DisplayName,
    string Description,
    bool ClientScopeable);

public sealed record RoleDto(
    Guid Id,
    string Name,
    string? Description,
    bool IsSystem,
    string? SystemKey,
    IReadOnlyList<string> Permissions,
    int AssignmentCount);

public sealed record CreateRoleRequest(
    string Name,
    string? Description,
    IReadOnlyList<string> Permissions);

public sealed record UpdateRoleRequest(
    string Name,
    string? Description,
    IReadOnlyList<string> Permissions);

public sealed record UserAssignmentDto(
    Guid RoleId,
    string RoleName,
    string? SystemKey,
    Guid? ClientId);

public sealed record UserDto(
    Guid Id,
    string Email,
    string? FirstName,
    string? LastName,
    bool IsActive,
    IReadOnlyList<UserAssignmentDto> Assignments);

public sealed record CreateUserRequest(
    string Email,
    string Password,
    string? FirstName,
    string? LastName,
    IReadOnlyList<AssignmentInput>? Assignments);

public sealed record UpdateUserRequest(
    string? FirstName,
    string? LastName,
    bool IsActive);

public sealed record AssignmentInput(Guid RoleId, Guid? ClientId);

public sealed record SetUserAssignmentsRequest(IReadOnlyList<AssignmentInput> Assignments);

public sealed record AuditEventDto(
    Guid Id,
    DateTime CreatedAt,
    Guid? ActorUserId,
    string? ActorEmail,
    string Action,
    string TargetType,
    Guid? TargetId,
    string Detail);

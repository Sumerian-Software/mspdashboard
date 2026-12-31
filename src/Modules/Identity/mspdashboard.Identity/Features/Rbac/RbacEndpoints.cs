using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Infrastructure;
using mspdashboard.Identity.Services;
using mspdashboard.Shared;

namespace mspdashboard.Identity.Features.Rbac;

[Transactional(typeof(IdentityDbContext))]
public static class PermissionCatalogHandler {
    [Authorize(Policy = "perm:roles.manage")]
    [WolverineGet("/api/admin/permissions")]
    public static IResult Handle(IRbacAdminService rbac) {
        if (!rbac.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(rbac.ListCatalog());
    }
}

[Transactional(typeof(IdentityDbContext))]
public static class RoleEndpoints {
    [Authorize(Policy = "perm-any:users.manage|roles.manage")]
    [WolverineGet("/api/admin/roles")]
    public static async Task<IResult> List(IRbacAdminService rbac, CancellationToken cancellationToken) {
        if (!rbac.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await rbac.ListRolesAsync(cancellationToken));
    }

    [Authorize(Policy = "perm:roles.manage")]
    [WolverinePost("/api/admin/roles")]
    public static async Task<IResult> Create(
        CreateRoleRequest request,
        ClaimsPrincipal actor,
        IRbacAdminService rbac,
        CancellationToken cancellationToken) {
        if (!rbac.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var (role, error) = await rbac.CreateRoleAsync(actor, request, cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Created($"/api/admin/roles/{role!.Id}", role);
    }

    [Authorize(Policy = "perm:roles.manage")]
    [WolverinePut("/api/admin/roles/{roleId:guid}")]
    public static async Task<IResult> Update(
        Guid roleId,
        UpdateRoleRequest request,
        ClaimsPrincipal actor,
        IRbacAdminService rbac,
        CancellationToken cancellationToken) {
        if (!rbac.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var (role, error) = await rbac.UpdateRoleAsync(actor, roleId, request, cancellationToken);
        if (error is not null) {
            var status = error.Contains("not found", StringComparison.OrdinalIgnoreCase)
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Results.Json(
                status == StatusCodes.Status404NotFound ? Problems.NotFound(error) : Problems.BadRequest(error),
                statusCode: status);
        }

        return Results.Ok(role);
    }

    [Authorize(Policy = "perm:roles.manage")]
    [WolverineDelete("/api/admin/roles/{roleId:guid}")]
    public static async Task<IResult> Delete(
        Guid roleId,
        ClaimsPrincipal actor,
        IRbacAdminService rbac,
        CancellationToken cancellationToken) {
        if (!rbac.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var error = await rbac.DeleteRoleAsync(actor, roleId, cancellationToken);
        if (error is not null) {
            var status = error.Contains("not found", StringComparison.OrdinalIgnoreCase)
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Results.Json(
                status == StatusCodes.Status404NotFound ? Problems.NotFound(error) : Problems.BadRequest(error),
                statusCode: status);
        }

        return Results.NoContent();
    }
}

[Transactional(typeof(IdentityDbContext))]
public static class UserEndpoints {
    [Authorize(Policy = "perm-any:users.read|users.manage")]
    [WolverineGet("/api/admin/users")]
    public static async Task<IResult> List(IRbacAdminService rbac, CancellationToken cancellationToken) {
        if (!rbac.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await rbac.ListUsersAsync(cancellationToken));
    }

    [Authorize(Policy = "perm:users.manage")]
    [WolverinePost("/api/admin/users")]
    public static async Task<IResult> Create(
        CreateUserRequest request,
        ClaimsPrincipal actor,
        IRbacAdminService rbac,
        CancellationToken cancellationToken) {
        if (!rbac.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var (user, error) = await rbac.CreateUserAsync(actor, request, cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Created($"/api/admin/users/{user!.Id}", user);
    }

    [Authorize(Policy = "perm:users.manage")]
    [WolverinePut("/api/admin/users/{userId:guid}")]
    public static async Task<IResult> Update(
        Guid userId,
        UpdateUserRequest request,
        ClaimsPrincipal actor,
        IRbacAdminService rbac,
        CancellationToken cancellationToken) {
        if (!rbac.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var (user, error) = await rbac.UpdateUserAsync(actor, userId, request, cancellationToken);
        if (error is not null) {
            var status = error.Contains("not found", StringComparison.OrdinalIgnoreCase)
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Results.Json(
                status == StatusCodes.Status404NotFound ? Problems.NotFound(error) : Problems.BadRequest(error),
                statusCode: status);
        }

        return Results.Ok(user);
    }

    [Authorize(Policy = "perm:users.manage")]
    [WolverinePut("/api/admin/users/{userId:guid}/roles")]
    public static async Task<IResult> SetRoles(
        Guid userId,
        SetUserAssignmentsRequest request,
        ClaimsPrincipal actor,
        IRbacAdminService rbac,
        CancellationToken cancellationToken) {
        if (!rbac.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var (user, error) = await rbac.SetAssignmentsAsync(actor, userId, request, cancellationToken);
        if (error is not null) {
            var status = error.Contains("not found", StringComparison.OrdinalIgnoreCase)
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Results.Json(
                status == StatusCodes.Status404NotFound ? Problems.NotFound(error) : Problems.BadRequest(error),
                statusCode: status);
        }

        return Results.Ok(user);
    }
}

[Transactional(typeof(IdentityDbContext))]
public static class AuditEndpoints {
    [Authorize(Policy = "perm:audit.read")]
    [WolverineGet("/api/admin/rbac-audit")]
    public static async Task<IResult> List(IRbacAdminService rbac, CancellationToken cancellationToken) {
        if (!rbac.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await rbac.ListAuditAsync(cancellationToken));
    }
}

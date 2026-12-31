using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Contracts;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Infrastructure;
using mspdashboard.Shared;

namespace mspdashboard.Integrations.Features.Estate;

[Transactional(typeof(IntegrationsDbContext))]
public static class EstateEndpoints {
    [Authorize(Policy = "perm:overview.read")]
    [WolverineGet("/api/estate/overview")]
    public static async Task<IResult> Overview(
        IEstateQuery estate,
        IPermissionChecker permissions,
        ClaimsPrincipal user,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (grant, error) = await EstateAccess.RequireAsync(
            permissions, user, Permissions.OverviewRead, clientId, cancellationToken);
        if (error is not null) {
            return error;
        }

        return Results.Ok(await estate.GetOverviewAsync(clientId, EstateAccess.Scope(grant), cancellationToken));
    }

    [Authorize(Policy = "perm:tools.read")]
    [WolverineGet("/api/estate/tools")]
    public static async Task<IResult> Tools(
        IEstateQuery estate,
        IPermissionChecker permissions,
        ClaimsPrincipal user,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (grant, error) = await EstateAccess.RequireAsync(
            permissions, user, Permissions.ToolsRead, clientId, cancellationToken);
        if (error is not null) {
            return error;
        }

        return Results.Ok(await estate.GetToolsAsync(clientId, EstateAccess.Scope(grant), cancellationToken));
    }

    [Authorize(Policy = "perm:inventory.read")]
    [WolverineGet("/api/estate/inventory")]
    public static async Task<IResult> Inventory(
        IEstateQuery estate,
        IPermissionChecker permissions,
        ClaimsPrincipal user,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (grant, error) = await EstateAccess.RequireAsync(
            permissions, user, Permissions.InventoryRead, clientId, cancellationToken);
        if (error is not null) {
            return error;
        }

        return Results.Ok(await estate.GetInventoryAsync(clientId, EstateAccess.Scope(grant), cancellationToken));
    }

    [Authorize(Policy = "perm:people.read")]
    [WolverineGet("/api/estate/people")]
    public static async Task<IResult> People(
        IEstateQuery estate,
        IPermissionChecker permissions,
        ClaimsPrincipal user,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (grant, error) = await EstateAccess.RequireAsync(
            permissions, user, Permissions.PeopleRead, clientId, cancellationToken);
        if (error is not null) {
            return error;
        }

        return Results.Ok(await estate.GetPeopleAsync(clientId, EstateAccess.Scope(grant), cancellationToken));
    }

    [Authorize(Policy = "perm:gaps.read")]
    [WolverineGet("/api/estate/gaps")]
    public static async Task<IResult> Gaps(
        IEstateQuery estate,
        IPermissionChecker permissions,
        ClaimsPrincipal user,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (grant, error) = await EstateAccess.RequireAsync(
            permissions, user, Permissions.GapsRead, clientId, cancellationToken);
        if (error is not null) {
            return error;
        }

        return Results.Ok(await estate.GetGapsAsync(clientId, EstateAccess.Scope(grant), cancellationToken));
    }

    [Authorize(Policy = "perm:clients.read")]
    [WolverineGet("/api/estate/clients")]
    public static async Task<IResult> Clients(
        IClientMapping mapping,
        IPermissionChecker permissions,
        ClaimsPrincipal user,
        CancellationToken cancellationToken) {
        if (!mapping.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (grant, error) = await EstateAccess.RequireAsync(
            permissions, user, Permissions.ClientsRead, null, cancellationToken);
        if (error is not null) {
            return error;
        }

        return Results.Ok(await mapping.ListMappedClientsAsync(cancellationToken, EstateAccess.Scope(grant)));
    }
}

[Transactional(typeof(IntegrationsDbContext))]
public static class ClientMappingEndpoints {
    [Authorize(Policy = "perm:clients.manage")]
    [WolverineGet("/api/admin/clients/mapping")]
    public static async Task<IResult> Board(IClientMapping mapping, CancellationToken cancellationToken) {
        if (!mapping.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await mapping.GetBoardAsync(cancellationToken));
    }

    [Authorize(Policy = "perm:clients.manage")]
    [WolverinePost("/api/admin/clients")]
    public static async Task<IResult> Create(
        CreateEstateClientRequest request,
        IClientMapping mapping,
        CancellationToken cancellationToken) {
        if (!mapping.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var (client, error) = await mapping.CreateAsync(request, cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Ok(client);
    }

    [Authorize(Policy = "perm:clients.manage")]
    [WolverinePost("/api/admin/clients/{clientId}/sources")]
    public static async Task<IResult> AddSources(
        Guid clientId,
        AddEstateClientSourcesRequest request,
        IClientMapping mapping,
        CancellationToken cancellationToken) {
        if (!mapping.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var (client, error) = await mapping.AddSourcesAsync(clientId, request, cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Ok(client);
    }

    [Authorize(Policy = "perm:clients.manage")]
    [WolverineDelete("/api/admin/clients/{clientId}/sources/{mappingId}")]
    public static async Task<IResult> RemoveSource(
        Guid clientId,
        Guid mappingId,
        IClientMapping mapping,
        CancellationToken cancellationToken) {
        if (!mapping.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var error = await mapping.RemoveSourceAsync(clientId, mappingId, cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.NotFound(error), statusCode: StatusCodes.Status404NotFound);
        }

        return Results.NoContent();
    }
}

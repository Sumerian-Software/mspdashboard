using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Infrastructure;

namespace mspdashboard.Integrations.Features.Estate;

[Transactional(typeof(IntegrationsDbContext))]
public static class EstateEndpoints {
    [Authorize]
    [WolverineGet("/api/estate/overview")]
    public static async Task<IResult> Overview(
        IEstateQuery estate,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await estate.GetOverviewAsync(clientId, cancellationToken));
    }

    [Authorize]
    [WolverineGet("/api/estate/tools")]
    public static async Task<IResult> Tools(
        IEstateQuery estate,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await estate.GetToolsAsync(clientId, cancellationToken));
    }

    [Authorize]
    [WolverineGet("/api/estate/inventory")]
    public static async Task<IResult> Inventory(
        IEstateQuery estate,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await estate.GetInventoryAsync(clientId, cancellationToken));
    }

    [Authorize]
    [WolverineGet("/api/estate/people")]
    public static async Task<IResult> People(
        IEstateQuery estate,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await estate.GetPeopleAsync(clientId, cancellationToken));
    }

    [Authorize]
    [WolverineGet("/api/estate/gaps")]
    public static async Task<IResult> Gaps(
        IEstateQuery estate,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await estate.GetGapsAsync(clientId, cancellationToken));
    }

    [Authorize]
    [WolverineGet("/api/estate/clients")]
    public static async Task<IResult> Clients(IClientMapping mapping, CancellationToken cancellationToken) {
        if (!mapping.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await mapping.ListMappedClientsAsync(cancellationToken));
    }
}

[Transactional(typeof(IntegrationsDbContext))]
public static class ClientMappingEndpoints {
    [Authorize(Roles = "TenantAdmin,PlatformAdmin")]
    [WolverineGet("/api/admin/clients/mapping")]
    public static async Task<IResult> Board(IClientMapping mapping, CancellationToken cancellationToken) {
        if (!mapping.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await mapping.GetBoardAsync(cancellationToken));
    }

    [Authorize(Roles = "TenantAdmin,PlatformAdmin")]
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

    [Authorize(Roles = "TenantAdmin,PlatformAdmin")]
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

    [Authorize(Roles = "TenantAdmin,PlatformAdmin")]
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

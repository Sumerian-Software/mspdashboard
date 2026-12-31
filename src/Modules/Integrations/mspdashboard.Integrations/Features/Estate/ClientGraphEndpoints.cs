using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Infrastructure;

namespace mspdashboard.Integrations.Features.Estate;

[Transactional(typeof(IntegrationsDbContext))]
public static class ClientGraphEndpoints {
    [Authorize(Roles = "TenantAdmin,PlatformAdmin")]
    [WolverineGet("/api/admin/clients/microsoft")]
    public static async Task<IResult> List(IClientGraphConnections connections, CancellationToken cancellationToken) {
        if (!connections.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await connections.ListAsync(cancellationToken));
    }

    [Authorize(Roles = "TenantAdmin,PlatformAdmin")]
    [WolverinePut("/api/admin/clients/microsoft")]
    public static async Task<IResult> Save(
        SaveClientGraphConnectionRequest request,
        IClientGraphConnections connections,
        CancellationToken cancellationToken) {
        if (!connections.HasTenantContext) {
            return Results.Json(Problems.BadRequest("Tenant context is required."), statusCode: StatusCodes.Status400BadRequest);
        }

        var (connection, error) = await connections.SaveAsync(request, cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Ok(connection);
    }

    [Authorize(Roles = "TenantAdmin,PlatformAdmin")]
    [WolverinePost("/api/admin/clients/microsoft/{connectionId}/check")]
    public static async Task<IResult> Check(
        Guid connectionId,
        IClientGraphConnections connections,
        CancellationToken cancellationToken) {
        if (!connections.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (result, error) = await connections.CheckAsync(connectionId, cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Ok(result);
    }

    [Authorize(Roles = "TenantAdmin,PlatformAdmin")]
    [WolverinePost("/api/admin/clients/microsoft/{connectionId}/sync")]
    public static async Task<IResult> Sync(
        Guid connectionId,
        IClientGraphConnections connections,
        CancellationToken cancellationToken) {
        if (!connections.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (result, error) = await connections.SyncAsync(connectionId, cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Ok(result);
    }
}

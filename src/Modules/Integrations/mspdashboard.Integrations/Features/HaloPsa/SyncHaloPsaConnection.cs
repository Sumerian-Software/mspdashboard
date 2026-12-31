using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Features.FirstWave;
using mspdashboard.Integrations.Infrastructure;
using mspdashboard.Integrations.Services;

namespace mspdashboard.Integrations.Features.HaloPsa;

[Transactional(typeof(IntegrationsDbContext))]

public static class SyncHaloPsaConnectionHandler {
    [Authorize(Policy = "perm:integrations.manage")]
    [WolverinePost("/api/admin/integrations/halopsa/sync")]
    public static async Task<IResult> Handle(
        IHaloPsaAdminService halo,
        CancellationToken cancellationToken) {
        if (!halo.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (result, error) = await halo.SyncAsync(cancellationToken);
        if (error is not null) {
            return Results.Json(Problems.BadRequest(error), statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Ok(result);
    }
}

[Transactional(typeof(IntegrationsDbContext))]
public static class ListHaloPsaRecordsHandler {
    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/halopsa/records")]
    public static async Task<IResult> Handle(
        IHaloPsaAdminService halo,
        CancellationToken cancellationToken) {
        if (!halo.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(new SyncedRecordListDto("halopsa", await halo.ListRecordsAsync(cancellationToken)));
    }
}

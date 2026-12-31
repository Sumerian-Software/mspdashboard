using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;

namespace mspdashboard.Integrations.Features.Estate;

[Transactional(typeof(IntegrationsDbContext))]
public static class EstateEndpoints {
    [Authorize]
    [WolverineGet("/api/estate/overview")]
    public static async Task<IResult> Overview(IEstateQuery estate, CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await estate.GetOverviewAsync(cancellationToken));
    }

    [Authorize]
    [WolverineGet("/api/estate/tools")]
    public static async Task<IResult> Tools(IEstateQuery estate, CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await estate.GetToolsAsync(cancellationToken));
    }

    [Authorize]
    [WolverineGet("/api/estate/inventory")]
    public static async Task<IResult> Inventory(IEstateQuery estate, CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await estate.GetInventoryAsync(cancellationToken));
    }

    [Authorize]
    [WolverineGet("/api/estate/people")]
    public static async Task<IResult> People(IEstateQuery estate, CancellationToken cancellationToken) {
        if (!estate.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await estate.GetPeopleAsync(cancellationToken));
    }
}

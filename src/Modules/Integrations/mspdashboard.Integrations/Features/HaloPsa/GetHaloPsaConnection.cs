using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Services;

namespace mspdashboard.Integrations.Features.HaloPsa;

[Transactional(typeof(IntegrationsDbContext))]

public static class GetHaloPsaConnectionHandler {
    [Authorize(Policy = "perm:integrations.manage")]
    [WolverineGet("/api/admin/integrations/halopsa")]
    public static async Task<IResult> Handle(
        IHaloPsaAdminService halo,
        CancellationToken cancellationToken) {
        if (!halo.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var item = await halo.GetAsync(cancellationToken);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }
}

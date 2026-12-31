using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Services;

namespace mspdashboard.Integrations.Features.HaloPsa;

[Transactional(typeof(IntegrationsDbContext))]

public static class GetHaloPsaStatusHandler {
    [Authorize(Policy = "perm-any:tools.read|integrations.manage")]
    [WolverineGet("/api/integrations/halopsa/status")]
    public static async Task<IResult> Handle(
        IHaloPsaAdminService halo,
        CancellationToken cancellationToken) {
        if (!halo.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await halo.GetStatusAsync(cancellationToken));
    }
}

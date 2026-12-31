using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;

namespace mspdashboard.Integrations.Features.Estate;

[Transactional(typeof(IntegrationsDbContext))]
public static class ThreatEndpoints {
    [Authorize]
    [WolverineGet("/api/estate/threats")]
    public static async Task<IResult> Threats(
        IThreatQuery threats,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!threats.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await threats.GetThreatsAsync(clientId, cancellationToken));
    }
}

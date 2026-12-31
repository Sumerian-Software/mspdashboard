using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Contracts;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Shared;

namespace mspdashboard.Integrations.Features.Estate;

[Transactional(typeof(IntegrationsDbContext))]
public static class ThreatEndpoints {
    [Authorize(Policy = "perm:threats.read")]
    [WolverineGet("/api/estate/threats")]
    public static async Task<IResult> Threats(
        IThreatQuery threats,
        IPermissionChecker permissions,
        ClaimsPrincipal user,
        [FromQuery] Guid? clientId,
        CancellationToken cancellationToken) {
        if (!threats.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        var (grant, error) = await EstateAccess.RequireAsync(
            permissions, user, Permissions.ThreatsRead, clientId, cancellationToken);
        if (error is not null) {
            return error;
        }

        return Results.Ok(await threats.GetThreatsAsync(clientId, EstateAccess.Scope(grant), cancellationToken));
    }
}

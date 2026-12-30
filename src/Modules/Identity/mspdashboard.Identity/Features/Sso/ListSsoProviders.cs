using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.Sso;

[Transactional(typeof(IdentityDbContext))]

public static class ListSsoProvidersHandler {
    [Authorize(Roles = AppRoles.TenantAdmin + "," + AppRoles.PlatformAdmin)]
    [WolverineGet("/api/admin/sso-providers")]
    public static async Task<IResult> Handle(ISsoAdminService sso, CancellationToken cancellationToken) {
        if (!sso.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return Results.Ok(await sso.ListAsync(cancellationToken));
    }
}

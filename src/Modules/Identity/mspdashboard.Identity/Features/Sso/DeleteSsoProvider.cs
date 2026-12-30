using Microsoft.AspNetCore.Authorization;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Features.Sso;

[Transactional(typeof(IdentityDbContext))]

public static class DeleteSsoProviderHandler {
    [Authorize(Roles = AppRoles.TenantAdmin + "," + AppRoles.PlatformAdmin)]
    [WolverineDelete("/api/admin/sso-providers/{id:guid}")]
    public static async Task<IResult> Handle(
        Guid id,
        ISsoAdminService sso,
        CancellationToken cancellationToken) {
        if (!sso.HasTenantContext) {
            return Results.BadRequest(new { error = "Tenant context is required." });
        }

        return await sso.DeleteAsync(id, cancellationToken) ? Results.NoContent() : Results.NotFound();
    }
}

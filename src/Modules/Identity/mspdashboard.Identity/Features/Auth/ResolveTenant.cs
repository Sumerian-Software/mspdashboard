using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Data;

namespace mspdashboard.Identity.Features.Auth;

[Transactional(typeof(IdentityDbContext))]

public static class ResolveTenantHandler {
    [AllowAnonymous]
    [WolverinePost("/api/auth/resolve-tenant")]
    public static async Task<IResult> Handle(
        ResolveTenantRequest request,
        ITenantLookup tenants,
        IdentityDbContext db,
        ITenantContext tenantContext,
        CancellationToken cancellationToken) {
        var subdomain = request.Subdomain?.Trim().ToLowerInvariant();
        string? emailDomain = null;
        if (!string.IsNullOrWhiteSpace(request.Email)) {
            var at = request.Email.Trim().LastIndexOf('@');
            if (at < 0 || at == request.Email.Trim().Length - 1) {
                return Results.BadRequest(new { error = "Email must include a domain." });
            }

            emailDomain = request.Email.Trim()[(at + 1)..].ToLowerInvariant();
        }

        if (string.IsNullOrWhiteSpace(subdomain) && string.IsNullOrWhiteSpace(emailDomain)) {
            return Results.BadRequest(new { error = "Provide an email or tenant subdomain." });
        }

        TenantInfo? tenant;
        if (!string.IsNullOrWhiteSpace(subdomain)) {
            tenant = await tenants.FindActiveBySubdomainAsync(subdomain, cancellationToken);
            if (tenant is null) {
                return Results.NotFound(new { error = "Tenant not found." });
            }
        } else {
            var mappedTenantId = await tenants.FindEmailDomainTenantIdAsync(emailDomain!, cancellationToken);
            if (mappedTenantId is null) {
                return Results.NotFound(new { error = "No tenant is mapped to that email domain." });
            }

            tenant = await tenants.FindActiveByIdAsync(mappedTenantId.Value, cancellationToken);
            if (tenant is null) {
                return Results.NotFound(new { error = "Tenant not found." });
            }
        }

        tenantContext.SetTenant(tenant.Id, tenant.Subdomain);
        var providers = await db.TenantSsoProviders.AsNoTracking()
            .Where(p => p.TenantId == tenant.Id && p.IsEnabled)
            .OrderBy(p => p.DisplayName)
            .Select(p => new SsoProviderPublicDto(p.Id, p.DisplayName, p.ProviderType))
            .ToListAsync(cancellationToken);

        return Results.Ok(new ResolveTenantResponse(tenant.Id, tenant.Subdomain, tenant.CompanyName, providers));
    }
}

using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using mspdashboard.Core.Contracts;

namespace mspdashboard.Integrations.Services;

/// <summary>
/// Resolves the current tenant from Core contracts when middleware has not already done so.
/// Wolverine HTTP handlers can run with a scoped <see cref="ITenantContext"/> that still needs this.
/// </summary>
public sealed class IntegrationsTenantResolver {
    private const string TenantIdClaimType = "tenant_id";
    private const string TenantSubdomainClaimType = "tenant_subdomain";

    private readonly ITenantContext _tenantContext;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ITenantLookup _tenants;

    public IntegrationsTenantResolver(
        ITenantContext tenantContext,
        IHttpContextAccessor httpContextAccessor,
        ITenantLookup tenants) {
        _tenantContext = tenantContext;
        _httpContextAccessor = httpContextAccessor;
        _tenants = tenants;
    }

    public bool EnsureResolved() {
        if (_tenantContext.IsResolved) {
            return true;
        }

        var http = _httpContextAccessor.HttpContext;
        if (http is null) {
            return false;
        }

        var header = http.Request.Headers[TenantHeaderNames.Subdomain].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(header)) {
            var fromHeader = _tenants.FindActiveBySubdomainAsync(header).GetAwaiter().GetResult();
            if (fromHeader is not null && ClaimsAllow(http.User, fromHeader)) {
                _tenantContext.SetTenant(fromHeader.Id, fromHeader.Subdomain);
                return true;
            }
        }

        if (http.User.Identity?.IsAuthenticated == true) {
            var subdomain = http.User.FindFirstValue(TenantSubdomainClaimType);
            if (!string.IsNullOrWhiteSpace(subdomain)) {
                var fromClaim = _tenants.FindActiveBySubdomainAsync(subdomain).GetAwaiter().GetResult();
                if (fromClaim is not null) {
                    _tenantContext.SetTenant(fromClaim.Id, fromClaim.Subdomain);
                    return true;
                }
            }

            var tenantIdValue = http.User.FindFirstValue(TenantIdClaimType);
            if (Guid.TryParse(tenantIdValue, out var tenantId)) {
                var tenant = _tenants.FindActiveByIdAsync(tenantId).GetAwaiter().GetResult();
                if (tenant is not null) {
                    _tenantContext.SetTenant(tenant.Id, tenant.Subdomain);
                    return true;
                }
            }
        }

        return _tenantContext.IsResolved;
    }

    private static bool ClaimsAllow(ClaimsPrincipal user, TenantInfo tenant) {
        if (user.Identity?.IsAuthenticated != true) {
            return true;
        }

        var idValue = user.FindFirstValue(TenantIdClaimType);
        var subdomainValue = user.FindFirstValue(TenantSubdomainClaimType);
        if (string.IsNullOrWhiteSpace(idValue) && string.IsNullOrWhiteSpace(subdomainValue)) {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(idValue) &&
            (!Guid.TryParse(idValue, out var claimTenantId) || claimTenantId != tenant.Id)) {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(subdomainValue) &&
            !string.Equals(subdomainValue, tenant.Subdomain, StringComparison.OrdinalIgnoreCase)) {
            return false;
        }

        return true;
    }
}

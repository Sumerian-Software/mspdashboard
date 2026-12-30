using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using mspdashboard.Core.Contracts;

namespace mspdashboard.Identity.Services;

public sealed class TenantContextAccessor : ITenantContextAccessor {
    private readonly ITenantContext _tenantContext;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ITenantLookup _tenants;

    public TenantContextAccessor(
        ITenantContext tenantContext,
        IHttpContextAccessor httpContextAccessor,
        ITenantLookup tenants) {
        _tenantContext = tenantContext;
        _httpContextAccessor = httpContextAccessor;
        _tenants = tenants;
    }

    public ITenantContext Current => _tenantContext;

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
            if (fromHeader is not null) {
                // Do not adopt a header tenant that conflicts with the caller's tenant claims (#14).
                if (!TenantClaimMatching.MatchesResolvedTenant(
                        http.User,
                        fromHeader.Id,
                        fromHeader.Subdomain)) {
                    return false;
                }

                _tenantContext.SetTenant(fromHeader.Id, fromHeader.Subdomain);
                return true;
            }
        }

        if (http.User.Identity?.IsAuthenticated == true) {
            var subdomain = http.User.FindFirstValue(TenantClaimMatching.TenantSubdomainClaimType);
            if (!string.IsNullOrWhiteSpace(subdomain)) {
                var fromClaim = _tenants.FindActiveBySubdomainAsync(subdomain).GetAwaiter().GetResult();
                if (fromClaim is not null) {
                    _tenantContext.SetTenant(fromClaim.Id, fromClaim.Subdomain);
                    return true;
                }
            }

            var tenantIdValue = http.User.FindFirstValue(TenantClaimMatching.TenantIdClaimType);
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
}

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity;

namespace mspdashboard.Host.Middleware;

public class TenantResolutionMiddleware {
    private static readonly HashSet<string> ReservedSubdomains = new(StringComparer.OrdinalIgnoreCase) {
        "www", "api", "portal", "app", "admin", "static", "assets"
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<TenantResolutionMiddleware> _logger;

    public TenantResolutionMiddleware(RequestDelegate next, ILogger<TenantResolutionMiddleware> logger) {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ITenantLookup tenants, ITenantContext tenantContext) {
        var host = context.Request.Host.Host;
        var subdomain = ExtractSubdomain(host);
        if (IsReservedOrEmpty(subdomain)) {
            subdomain = context.Request.Headers[TenantHeaderNames.Subdomain].FirstOrDefault();
        }

        context.Items["TenantContext"] = tenantContext;

        if (!string.IsNullOrEmpty(subdomain) &&
            !subdomain.Equals("localhost", StringComparison.OrdinalIgnoreCase) &&
            !ReservedSubdomains.Contains(subdomain)) {
            await ResolveBySubdomainAsync(subdomain, tenants, tenantContext, context.RequestAborted);
        } else {
            _logger.LogDebug("No tenant subdomain detected before authentication");
        }

        await _next(context);

        // After auth middleware runs in the pipeline we cannot see claims here; claims are available
        // only after UseAuthentication. A follow-up middleware handles claim-based resolution.
    }

    internal static async Task ResolveBySubdomainAsync(
        string subdomain,
        ITenantLookup tenants,
        ITenantContext tenantContext,
        CancellationToken cancellationToken) {
        var tenant = await tenants.FindActiveBySubdomainAsync(subdomain, cancellationToken);
        if (tenant is not null) {
            tenantContext.SetTenant(tenant.Id, tenant.Subdomain);
        }
    }

    private static bool IsReservedOrEmpty(string? subdomain) {
        return string.IsNullOrEmpty(subdomain) || ReservedSubdomains.Contains(subdomain);
    }

    private static string? ExtractSubdomain(string host) {
        if (System.Net.IPAddress.TryParse(host, out _)) {
            return null;
        }

        var parts = host.Split('.');
        if (parts.Length >= 3 && !host.Contains("localhost", StringComparison.OrdinalIgnoreCase)) {
            return parts[0];
        }
        return null;
    }
}

public class ClaimTenantResolutionMiddleware {
    private readonly RequestDelegate _next;
    private readonly ILogger<ClaimTenantResolutionMiddleware> _logger;

    public ClaimTenantResolutionMiddleware(RequestDelegate next, ILogger<ClaimTenantResolutionMiddleware> logger) {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ITenantLookup tenants,
        ITenantContext tenantContext) {
        var pathExempt = IsAuthFlowPath(context.Request.Path);

        if (tenantContext.IsResolved &&
            !pathExempt &&
            context.User.Identity?.IsAuthenticated == true &&
            !TenantClaimMatching.IsExempt(context.User) &&
            !TenantClaimMatching.ClaimsMatch(
                context.User,
                tenantContext.TenantId!.Value,
                tenantContext.Subdomain!)) {
            _logger.LogWarning(
                "Tenant mismatch rejected: resolved {ResolvedTenantId}/{ResolvedSubdomain} does not match claims tenant_id={ClaimTenantId}, tenant_subdomain={ClaimSubdomain}",
                tenantContext.TenantId,
                tenantContext.Subdomain,
                context.User.FindFirstValue(TenantClaimMatching.TenantIdClaimType),
                context.User.FindFirstValue(TenantClaimMatching.TenantSubdomainClaimType));

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(
                new ProblemDetails {
                    Title = "Tenant mismatch",
                    Status = StatusCodes.Status403Forbidden,
                    Detail = "The authenticated user does not belong to the requested tenant."
                },
                options: null,
                contentType: "application/problem+json");
            return;
        }

        if (!tenantContext.IsResolved && context.User.Identity?.IsAuthenticated == true) {
            var subdomain = context.User.FindFirstValue(TenantClaimMatching.TenantSubdomainClaimType);
            if (!string.IsNullOrWhiteSpace(subdomain)) {
                await TenantResolutionMiddleware.ResolveBySubdomainAsync(
                    subdomain, tenants, tenantContext, context.RequestAborted);
                _logger.LogDebug("Resolved tenant from auth claims: {Subdomain}", subdomain);
            } else {
                var tenantIdValue = context.User.FindFirstValue(TenantClaimMatching.TenantIdClaimType);
                if (Guid.TryParse(tenantIdValue, out var tenantId)) {
                    var tenant = await tenants.FindActiveByIdAsync(tenantId, context.RequestAborted);
                    if (tenant is not null) {
                        tenantContext.SetTenant(tenant.Id, tenant.Subdomain);
                    }
                }
            }
        }

        await _next(context);
    }

    /// <summary>
    /// Anonymous / auth-flow endpoints that must keep working when a stale or other-tenant cookie
    /// is present (login, logout, resolve-tenant, SSO, first-run setup). Issue #14.
    /// </summary>
    internal static bool IsAuthFlowPath(PathString path) {
        var value = path.Value;
        if (string.IsNullOrEmpty(value)) {
            return false;
        }

        if (value.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("/api/auth/logout", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("/api/auth/token", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("/api/auth/resolve-tenant", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("/api/auth/forgot-password", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("/api/auth/reset-password", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("/api/setup", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("/api/setup/status", StringComparison.OrdinalIgnoreCase)) {
            return true;
        }

        return value.StartsWith("/api/auth/sso/", StringComparison.OrdinalIgnoreCase);
    }
}

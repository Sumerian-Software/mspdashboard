using Microsoft.AspNetCore.Mvc;
using mspdashboard.Core.Contracts;

namespace mspdashboard.Host.Middleware;

/// <summary>
/// Authenticated data APIs fail closed when tenant context is missing.
/// Auth-flow, health, and platform tenant-create stay exempt.
/// </summary>
public sealed class RequireTenantContextMiddleware {
    private readonly RequestDelegate _next;

    public RequireTenantContextMiddleware(RequestDelegate next) {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext) {
        if (context.User.Identity?.IsAuthenticated == true &&
            RequiresTenant(context.Request.Path) &&
            !tenantContext.IsResolved) {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(
                new ProblemDetails {
                    Title = "Tenant context required",
                    Status = StatusCodes.Status403Forbidden,
                    Detail = "A resolved tenant is required for this request."
                },
                options: null,
                contentType: "application/problem+json");
            return;
        }

        await _next(context);
    }

    internal static bool RequiresTenant(PathString path) {
        var value = path.Value;
        if (string.IsNullOrEmpty(value) || !value.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)) {
            return false;
        }

        if (ClaimTenantResolutionMiddleware.IsAuthFlowPath(path) ||
            value.Equals("/api/health", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("/api/health/ready", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("/api/tenants", StringComparison.OrdinalIgnoreCase)) {
            return false;
        }

        return true;
    }
}

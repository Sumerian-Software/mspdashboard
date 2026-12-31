using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace mspdashboard.Host.Infrastructure;

public static class DashboardRateLimitingExtensions {
    public static WebApplicationBuilder AddDashboardRateLimiting(this WebApplicationBuilder builder) {
        builder.Services.AddRateLimiter(options => {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext => {
                if (!IsAuthThrottlePath(httpContext.Request.Path)) {
                    return RateLimitPartition.GetNoLimiter("open");
                }

                var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(
                    ip,
                    _ => new FixedWindowRateLimiterOptions {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });
        });
        return builder;
    }

    internal static bool IsAuthThrottlePath(PathString path) {
        var value = path.Value;
        if (string.IsNullOrEmpty(value)) {
            return false;
        }

        return value.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("/api/auth/token", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("/api/auth/resolve-tenant", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("/api/auth/forgot-password", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("/api/auth/reset-password", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("/api/setup", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("/api/auth/sso/", StringComparison.OrdinalIgnoreCase);
    }
}

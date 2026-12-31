using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Wolverine.Attributes;
using Wolverine.Http;
using mspdashboard.Core.Data;

namespace mspdashboard.Host.Features.Health;

[NonTransactional]

public static class GetHealthEndpoint {
    [AllowAnonymous]
    [WolverineGet("/api/health")]
    public static async Task<HealthResponse> Get(
        GetHealthQuery query,
        IDistributedCache cache,
        IConfiguration configuration,
        ApplicationDbContext db) {
        return await HealthProbe.ReadAsync(cache, configuration, db);
    }
}

[NonTransactional]
public static class GetReadyEndpoint {
    [AllowAnonymous]
    [WolverineGet("/api/health/ready")]
    public static async Task<IResult> Get(
        GetHealthQuery query,
        IDistributedCache cache,
        IConfiguration configuration,
        ApplicationDbContext db) {
        var health = await HealthProbe.ReadAsync(cache, configuration, db);
        return health.Database == "ok"
            ? Results.Ok(health)
            : Results.Json(health, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}

internal static class HealthProbe {
    public static async Task<HealthResponse> ReadAsync(
        IDistributedCache cache,
        IConfiguration configuration,
        ApplicationDbContext db) {
        var cacheStatus = "memory";
        if (!string.IsNullOrEmpty(configuration.GetConnectionString("Redis"))) {
            try {
                await cache.GetAsync("health:redis");
                cacheStatus = "redis";
            } catch (Exception) {
                cacheStatus = "redis-unreachable";
            }
        }

        var database = "unreachable";
        try {
            if (await db.Database.CanConnectAsync()) {
                database = "ok";
            }
        } catch (Exception) {
            database = "unreachable";
        }

        return new HealthResponse(
            Status: database == "ok" ? "Healthy" : "Unhealthy",
            Timestamp: DateTime.UtcNow,
            Cache: cacheStatus,
            Database: database
        );
    }
}

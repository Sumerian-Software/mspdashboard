using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Wolverine.Attributes;
using mspdashboard.Core.Contracts;
using mspdashboard.Core.Infrastructure;

namespace mspdashboard.Core.Features.Tenants;

public static class TenantCreatedHandler {
    [NonTransactional]
    public static async Task Handle(
        TenantCreatedEvent message,
        IDistributedCache cache,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken) {
        var logger = loggerFactory.CreateLogger(nameof(TenantCreatedHandler));
        logger.LogInformation(
            "Tenant created {TenantId} ({Subdomain})",
            message.TenantId,
            message.Subdomain);
        await TenantCache.SetAsync(cache, message.TenantId, message.Subdomain, cancellationToken);
    }
}

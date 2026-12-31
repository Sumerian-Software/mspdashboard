using Microsoft.Extensions.Logging;
using Wolverine.Attributes;
using mspdashboard.Core.Contracts;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Data;

namespace mspdashboard.Identity.Features.Tenants;

public static class TenantCreatedHandler {
    [Transactional(typeof(IdentityDbContext))]
    public static async Task Handle(
        TenantCreatedEvent message,
        IRbacBootstrap rbac,
        ITenantContext tenantContext,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken) {
        tenantContext.SetTenant(message.TenantId, message.Subdomain);
        await rbac.EnsureTenantAsync(message.TenantId, cancellationToken);
        var logger = loggerFactory.CreateLogger(nameof(TenantCreatedHandler));
        logger.LogInformation(
            "Identity seeded RBAC roles for tenant {TenantId} ({Subdomain})",
            message.TenantId,
            message.Subdomain);
    }
}

using Microsoft.Extensions.Logging;
using Wolverine.Attributes;
using mspdashboard.Core.Contracts;

namespace mspdashboard.Identity.Features.Tenants;

public static class TenantCreatedHandler {
    [NonTransactional]
    public static void Handle(TenantCreatedEvent message, ILoggerFactory loggerFactory) {
        var logger = loggerFactory.CreateLogger(nameof(TenantCreatedHandler));
        logger.LogInformation(
            "Identity observed tenant created {TenantId} ({Subdomain})",
            message.TenantId,
            message.Subdomain);
    }
}

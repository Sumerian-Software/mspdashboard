using Microsoft.Extensions.Logging;
using Wolverine.Attributes;
using mspdashboard.Integrations.Contracts;

namespace mspdashboard.Integrations.Features.FirstWave;

public static class IntegrationConnectionCheckedHandler {
    [NonTransactional]
    public static void Handle(IntegrationConnectionCheckedEvent message, ILoggerFactory loggerFactory) {
        var logger = loggerFactory.CreateLogger(nameof(IntegrationConnectionCheckedHandler));
        logger.LogInformation(
            "{Provider} connection check for tenant {TenantId}: connected={Connected} failure={FailureCode}",
            message.Provider,
            message.TenantId,
            message.Connected,
            message.FailureCode);
    }
}

public static class IntegrationSyncCompletedHandler {
    [NonTransactional]
    public static void Handle(IntegrationSyncCompletedEvent message, ILoggerFactory loggerFactory) {
        var logger = loggerFactory.CreateLogger(nameof(IntegrationSyncCompletedHandler));
        logger.LogInformation(
            "{Provider} sync for tenant {TenantId}: succeeded={Succeeded} failure={FailureCode} resources={ResourceCount}",
            message.Provider,
            message.TenantId,
            message.Succeeded,
            message.FailureCode,
            message.Counts.Count);
    }
}

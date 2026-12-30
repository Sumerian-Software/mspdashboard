using Microsoft.Extensions.Logging;
using Wolverine.Attributes;
using mspdashboard.Integrations.Contracts;

namespace mspdashboard.Integrations.Features.HaloPsa;

public static class HaloPsaConnectionCheckedHandler {
    [NonTransactional]
    public static void Handle(HaloPsaConnectionCheckedEvent message, ILoggerFactory loggerFactory) {
        var logger = loggerFactory.CreateLogger(nameof(HaloPsaConnectionCheckedHandler));
        logger.LogInformation(
            "HaloPSA connection check for tenant {TenantId}: connected={Connected} failure={FailureCode}",
            message.TenantId,
            message.Connected,
            message.FailureCode);
    }
}

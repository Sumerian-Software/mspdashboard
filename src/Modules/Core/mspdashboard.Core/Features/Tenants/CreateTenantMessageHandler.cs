using Wolverine;
using Wolverine.Attributes;
using mspdashboard.Core.Contracts;
using mspdashboard.Core.Data;
using mspdashboard.Core.Infrastructure;

namespace mspdashboard.Core.Features.Tenants;

public static class CreateTenantMessageHandler {
    [Transactional(typeof(ApplicationDbContext))]
    public static async Task<CreateTenantResult> Handle(
        CreateTenantMessage message,
        TenantWriter writer,
        IMessageBus bus,
        CancellationToken cancellationToken) {
        var result = await writer.CreateAsync(message, cancellationToken);
        if (result.Succeeded && result.Tenant is not null) {
            await bus.PublishAsync(new TenantCreatedEvent(
                result.Tenant.TenantId,
                result.Tenant.Subdomain,
                result.Tenant.CompanyName));
        }

        return result;
    }
}

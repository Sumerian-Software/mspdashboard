using Microsoft.EntityFrameworkCore;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Data;

namespace mspdashboard.Identity.Services;

public sealed class SsoProviderRuntime : ISsoProviderRuntime {
    private readonly IdentityDbContext _db;

    public SsoProviderRuntime(IdentityDbContext db) {
        _db = db;
    }

    public async Task<SsoProviderRuntimeInfo?> FindEnabledAsync(
        Guid providerId,
        CancellationToken cancellationToken = default) {
        var provider = await _db.TenantSsoProviders.AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == providerId && p.IsEnabled, cancellationToken);
        if (provider is null) {
            return null;
        }

        return new SsoProviderRuntimeInfo(
            provider.Id,
            provider.TenantId,
            provider.ProviderType,
            provider.DisplayName,
            provider.Authority,
            provider.ClientId,
            provider.ClientSecretProtected,
            provider.Scopes,
            provider.IsEnabled);
    }

    public Task<bool> IsEnabledAsync(Guid providerId, CancellationToken cancellationToken = default) {
        return _db.TenantSsoProviders.AsNoTracking()
            .IgnoreQueryFilters()
            .AnyAsync(p => p.Id == providerId && p.IsEnabled, cancellationToken);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using mspdashboard.Core.Contracts;
using mspdashboard.Core.Data;

namespace mspdashboard.Core.Infrastructure;

public sealed class TenantLookup : ITenantLookup {
    private readonly ApplicationDbContext _db;
    private readonly IDistributedCache _cache;

    public TenantLookup(ApplicationDbContext db, IDistributedCache cache) {
        _db = db;
        _cache = cache;
    }

    public Task<bool> AnyAsync(CancellationToken cancellationToken = default) {
        return _db.Tenants.AsNoTracking().AnyAsync(cancellationToken);
    }

    public async Task<TenantInfo?> FindByIdAsync(Guid tenantId, CancellationToken cancellationToken = default) {
        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
        return tenant is null ? null : ToInfo(tenant);
    }

    public async Task<TenantInfo?> FindActiveByIdAsync(Guid tenantId, CancellationToken cancellationToken = default) {
        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == tenantId && t.IsActive, cancellationToken);
        return tenant is null ? null : ToInfo(tenant);
    }

    public async Task<TenantInfo?> FindActiveBySubdomainAsync(
        string subdomain,
        CancellationToken cancellationToken = default) {
        var normalized = subdomain.Trim().ToLowerInvariant();
        var cached = await _cache.GetStringAsync(TenantCache.Key(normalized), cancellationToken);
        if (TenantCache.TryRead(cached, out var tenantId, out var cachedSubdomain)) {
            var cachedTenant = await FindActiveByIdAsync(tenantId, cancellationToken);
            if (cachedTenant is not null &&
                cachedTenant.Subdomain.Equals(cachedSubdomain, StringComparison.OrdinalIgnoreCase)) {
                return cachedTenant;
            }
        }

        var tenant = await _db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Subdomain == normalized && t.IsActive, cancellationToken);
        if (tenant is null) {
            return null;
        }

        await TenantCache.SetAsync(_cache, tenant.Id, tenant.Subdomain, cancellationToken);
        return ToInfo(tenant);
    }

    public async Task<TenantInfo?> FindActiveByEmailDomainAsync(
        string emailDomain,
        CancellationToken cancellationToken = default) {
        var normalized = emailDomain.Trim().ToLowerInvariant();
        var mapping = await _db.TenantEmailDomains.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Domain == normalized, cancellationToken);
        if (mapping is null) {
            return null;
        }

        return await FindActiveByIdAsync(mapping.TenantId, cancellationToken);
    }

    public async Task<Guid?> FindEmailDomainTenantIdAsync(
        string emailDomain,
        CancellationToken cancellationToken = default) {
        var normalized = emailDomain.Trim().ToLowerInvariant();
        var mapping = await _db.TenantEmailDomains.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Domain == normalized, cancellationToken);
        return mapping?.TenantId;
    }

    private static TenantInfo ToInfo(Entities.Tenant tenant) {
        return new TenantInfo(
            tenant.Id,
            tenant.Subdomain,
            tenant.CompanyName,
            tenant.IsActive,
            tenant.CreatedAt,
            tenant.ContactEmail,
            tenant.ContactPhone);
    }
}

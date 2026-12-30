using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using mspdashboard.Core.Contracts;
using mspdashboard.Core.Data;
using mspdashboard.Core.Entities;

namespace mspdashboard.Core.Infrastructure;

public sealed class TenantWriter {
    private readonly ApplicationDbContext _db;
    private readonly IDistributedCache _cache;

    public TenantWriter(ApplicationDbContext db, IDistributedCache cache) {
        _db = db;
        _cache = cache;
    }

    public async Task<CreateTenantResult> CreateAsync(
        CreateTenantMessage message,
        CancellationToken cancellationToken) {
        if (message.RequireNoExistingTenants && await _db.Tenants.AnyAsync(cancellationToken)) {
            return new CreateTenantResult(false, true, "This instance is already set up.", null);
        }

        var subdomain = message.Subdomain.Trim().ToLowerInvariant();
        var exists = await _db.Tenants.AsNoTracking()
            .AnyAsync(t => t.Subdomain == subdomain, cancellationToken);
        if (exists) {
            return new CreateTenantResult(
                false,
                true,
                $"A tenant with subdomain '{subdomain}' already exists.",
                null);
        }

        var tenant = new Tenant {
            Id = Guid.NewGuid(),
            Subdomain = subdomain,
            CompanyName = message.CompanyName,
            ContactEmail = message.ContactEmail,
            ContactPhone = message.ContactPhone,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _db.Tenants.Add(tenant);

        if (!string.IsNullOrWhiteSpace(message.EmailDomain)) {
            _db.TenantEmailDomains.Add(new TenantEmailDomain {
                Id = Guid.NewGuid(),
                TenantId = tenant.Id,
                Domain = message.EmailDomain.Trim().ToLowerInvariant(),
                CreatedAt = DateTime.UtcNow
            });
        }

        try {
            await _db.SaveChangesAsync(cancellationToken);
        } catch (DbUpdateException) {
            return new CreateTenantResult(false, true, "The tenant could not be created.", null);
        }

        await TenantCache.SetAsync(_cache, tenant.Id, tenant.Subdomain, cancellationToken);

        var response = new TenantCreatedResponse(tenant.Id, tenant.Subdomain, tenant.CompanyName);
        return new CreateTenantResult(true, false, null, response);
    }
}

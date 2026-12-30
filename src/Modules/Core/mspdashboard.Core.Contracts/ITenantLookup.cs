namespace mspdashboard.Core.Contracts;

public interface ITenantLookup {
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);

    Task<TenantInfo?> FindByIdAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task<TenantInfo?> FindActiveByIdAsync(Guid tenantId, CancellationToken cancellationToken = default);

    Task<TenantInfo?> FindActiveBySubdomainAsync(string subdomain, CancellationToken cancellationToken = default);

    Task<TenantInfo?> FindActiveByEmailDomainAsync(string emailDomain, CancellationToken cancellationToken = default);

    Task<Guid?> FindEmailDomainTenantIdAsync(string emailDomain, CancellationToken cancellationToken = default);
}

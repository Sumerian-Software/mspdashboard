namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// Matches public threat catalogs to products and vendors already in the estate.
/// Callers must not query Integrations tables.
/// </summary>
public interface IThreatQuery {
    bool HasTenantContext { get; }

    Task<EstateThreatListDto> GetThreatsAsync(Guid? clientId, EstateClientScope scope, CancellationToken cancellationToken);
}

namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// Maps stored vendor client records onto MSP clients.
/// Callers must not query Integrations tables.
/// </summary>
public interface IClientMapping {
    bool HasTenantContext { get; }

    Task<EstateClientListDto> ListMappedClientsAsync(
        CancellationToken cancellationToken,
        EstateClientScope? scope = null);

    Task<EstateClientMappingBoardDto> GetBoardAsync(CancellationToken cancellationToken);

    Task<(EstateClientDto? Client, string? Error)> CreateAsync(
        CreateEstateClientRequest request,
        CancellationToken cancellationToken);

    Task<(EstateClientDto? Client, string? Error)> AddSourcesAsync(
        Guid clientId,
        AddEstateClientSourcesRequest request,
        CancellationToken cancellationToken);

    Task<string?> RemoveSourceAsync(Guid clientId, Guid mappingId, CancellationToken cancellationToken);
}

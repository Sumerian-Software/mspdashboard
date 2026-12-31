namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// Read contract for the signed-in estate: tools, inventory snapshots, people snapshots, and device gaps.
/// Implementations read the Integrations store. Callers must not query Integrations tables.
/// </summary>
public interface IEstateQuery {
    bool HasTenantContext { get; }

    Task<EstateOverviewDto> GetOverviewAsync(Guid? clientId, CancellationToken cancellationToken);

    Task<EstateToolListDto> GetToolsAsync(Guid? clientId, CancellationToken cancellationToken);

    Task<EstateRecordListDto> GetInventoryAsync(Guid? clientId, CancellationToken cancellationToken);

    Task<EstateRecordListDto> GetPeopleAsync(Guid? clientId, CancellationToken cancellationToken);

    Task<EstateGapListDto> GetGapsAsync(Guid? clientId, CancellationToken cancellationToken);
}

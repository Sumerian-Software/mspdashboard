namespace mspdashboard.Integrations.Contracts;

public sealed record EstateClientDto(
    Guid Id,
    string DisplayName,
    int SourceCount);

public sealed record EstateClientListDto(
    IReadOnlyList<EstateClientDto> Clients,
    int SyncedClientRecordCount);

public sealed record EstateClientSourceKey(
    string Provider,
    string ResourceType,
    string ExternalId);

public sealed record EstateClientSourceDto(
    Guid? MappingId,
    Guid? ClientId,
    string? ClientDisplayName,
    string Provider,
    string ProviderDisplayName,
    string ResourceType,
    string ExternalId,
    string DisplayName,
    bool SnapshotPresent);

public sealed record EstateClientMappingBoardDto(
    IReadOnlyList<EstateClientDto> Clients,
    IReadOnlyList<EstateClientSourceDto> Sources);

public sealed record CreateEstateClientRequest(
    string DisplayName,
    IReadOnlyList<EstateClientSourceKey> Sources);

public sealed record AddEstateClientSourcesRequest(
    IReadOnlyList<EstateClientSourceKey> Sources);

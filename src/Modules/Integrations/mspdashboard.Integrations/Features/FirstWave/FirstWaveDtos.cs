namespace mspdashboard.Integrations.Features.FirstWave;

public sealed record ConnectionCheckFields(
    bool? LastCheckSucceeded,
    string? LastCheckFailureCode,
    string? LastCheckMessage,
    string? LastCheckLiveFact,
    DateTime? LastCheckedAt,
    bool? LastSyncSucceeded,
    string? LastSyncFailureCode,
    string? LastSyncMessage,
    IReadOnlyDictionary<string, int>? LastSyncCounts,
    DateTime? LastSyncedAt);

public sealed record VendorCheckResponse(
    bool Connected,
    string? FailureCode,
    string Message,
    string? LiveFact,
    DateTime CheckedAt);

public sealed record VendorSyncResponse(
    bool Succeeded,
    string? FailureCode,
    string Message,
    IReadOnlyDictionary<string, int> Counts,
    DateTime SyncedAt);

public sealed record VendorStatusDto(
    string Provider,
    string DisplayName,
    bool Configured,
    bool? Connected,
    string? FailureCode,
    string? Message,
    string? LiveFact,
    DateTime? LastCheckedAt,
    bool? LastSyncSucceeded,
    string? LastSyncMessage,
    IReadOnlyDictionary<string, int>? LastSyncCounts,
    DateTime? LastSyncedAt,
    bool ConnectorAvailable = true);

public sealed record IntegrationsCatalogDto(
    IReadOnlyList<VendorStatusDto> Integrations);

public sealed record SyncedRecordDto(
    string ResourceType,
    string ExternalId,
    string DisplayName,
    DateTime SyncedAt);

public sealed record SyncedRecordListDto(
    string Provider,
    IReadOnlyList<SyncedRecordDto> Records);

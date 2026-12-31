namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// Integration event published by Integrations after a first-wave read-only sync.
/// Counts are record totals by resource type. Payloads stay in the Integrations store.
/// </summary>
public sealed record IntegrationSyncCompletedEvent(
    Guid TenantId,
    string Provider,
    bool Succeeded,
    string? FailureCode,
    IReadOnlyList<IntegrationSyncCount> Counts);

public sealed record IntegrationSyncCount(string ResourceType, int Count);

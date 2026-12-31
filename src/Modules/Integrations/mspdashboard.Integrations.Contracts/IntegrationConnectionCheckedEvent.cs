namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// Integration event published by Integrations after a first-wave vendor connection check.
/// HaloPSA keeps its own <see cref="HaloPsaConnectionCheckedEvent"/>.
/// </summary>
public sealed record IntegrationConnectionCheckedEvent(
    Guid TenantId,
    string Provider,
    bool Connected,
    string? FailureCode,
    string? LiveFact);

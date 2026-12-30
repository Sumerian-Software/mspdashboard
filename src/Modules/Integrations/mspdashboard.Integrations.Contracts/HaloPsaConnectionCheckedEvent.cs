namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// Integration event published by Integrations after a HaloPSA connection check.
/// </summary>
public sealed record HaloPsaConnectionCheckedEvent(
    Guid TenantId,
    bool Connected,
    string? FailureCode,
    string? LiveFact);

namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// Direct app-only connections to client Microsoft tenants.
/// Secrets are stored protected and never returned.
/// </summary>
public interface IClientGraphConnections {
    bool HasTenantContext { get; }

    Task<ClientGraphConnectionListDto> ListAsync(CancellationToken cancellationToken);

    Task<(ClientGraphConnectionDto? Connection, string? Error)> SaveAsync(
        SaveClientGraphConnectionRequest request,
        CancellationToken cancellationToken);

    Task<(ClientGraphCheckResponse? Result, string? Error)> CheckAsync(
        Guid connectionId,
        CancellationToken cancellationToken);

    Task<(ClientGraphSyncResponse? Result, string? Error)> SyncAsync(
        Guid connectionId,
        CancellationToken cancellationToken);
}

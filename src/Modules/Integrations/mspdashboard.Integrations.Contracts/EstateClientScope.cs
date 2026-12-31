namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// Client visibility for an estate read. AllowedClientIds is ignored when AllClients is true.
/// </summary>
public sealed record EstateClientScope(bool AllClients, IReadOnlyList<Guid>? AllowedClientIds) {
    public static EstateClientScope Unrestricted { get; } = new(true, null);

    public static EstateClientScope FromGrant(bool allClients, IReadOnlyList<Guid> clientIds) =>
        allClients ? Unrestricted : new(false, clientIds);
}

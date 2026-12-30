namespace mspdashboard.Identity.Contracts;

public sealed record AuthenticatedApiKey(
    Guid ApiKeyId,
    Guid UserId,
    Guid TenantId,
    DateTime? LastUsedAt);

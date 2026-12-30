namespace mspdashboard.Core.Contracts;

public sealed record CreateTenantResult(
    bool Succeeded,
    bool Conflict,
    string? Error,
    TenantCreatedResponse? Tenant);

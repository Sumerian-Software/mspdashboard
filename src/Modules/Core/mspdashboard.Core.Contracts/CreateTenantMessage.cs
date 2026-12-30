namespace mspdashboard.Core.Contracts;

/// <summary>
/// In-process command other modules send to Core to create a tenant.
/// </summary>
public sealed record CreateTenantMessage(
    string Subdomain,
    string CompanyName,
    string? ContactEmail,
    string? ContactPhone,
    string? EmailDomain = null,
    bool RequireNoExistingTenants = false);

namespace mspdashboard.Core.Contracts;

public sealed record TenantInfo(
    Guid Id,
    string Subdomain,
    string CompanyName,
    bool IsActive,
    DateTime CreatedAt,
    string? ContactEmail,
    string? ContactPhone);

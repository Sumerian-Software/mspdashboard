namespace mspdashboard.Core.Contracts;

public sealed record TenantCreatedResponse(Guid TenantId, string Subdomain, string CompanyName);

namespace mspdashboard.Core.Contracts;

/// <summary>
/// Integration event published by Core after a tenant is created.
/// </summary>
public sealed record TenantCreatedEvent(Guid TenantId, string Subdomain, string CompanyName);

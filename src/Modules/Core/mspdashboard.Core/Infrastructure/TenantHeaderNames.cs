namespace mspdashboard.Core.Infrastructure;

/// <summary>
/// Compatibility alias for host tests and middleware that already import Core.Infrastructure.
/// </summary>
public static class TenantHeaderNames {
    public const string Subdomain = Contracts.TenantHeaderNames.Subdomain;
}

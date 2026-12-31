namespace mspdashboard.Host.Infrastructure;

/// <summary>
/// Allows only same-origin relative paths. Rejects protocol-relative URLs such as //evil.example.
/// </summary>
public static class LocalReturnUrl {
    public static string Sanitize(string? returnUrl) {
        if (string.IsNullOrWhiteSpace(returnUrl)) {
            return "/";
        }

        var value = returnUrl.Trim();
        if (!value.StartsWith('/') ||
            value.StartsWith("//", StringComparison.Ordinal) ||
            value.StartsWith("/\\", StringComparison.Ordinal) ||
            value.Contains('\\') ||
            value.Contains("://", StringComparison.Ordinal)) {
            return "/";
        }

        return value;
    }
}

namespace mspdashboard.Integrations.Vendors;

internal static class UrlRules {
    public static bool TryNormalizeAbsoluteHttpUrl(
        string? value,
        string label,
        out Uri uri,
        out string error) {
        uri = null!;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(value)) {
            error = $"{label} is required.";
            return false;
        }

        var trimmed = value.Trim().TrimEnd('/');
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp) ||
            string.IsNullOrWhiteSpace(parsed.Host) ||
            !string.IsNullOrEmpty(parsed.UserInfo)) {
            error = $"{label} must be an absolute http or https URL.";
            return false;
        }

        uri = parsed;
        return true;
    }

    public static string FormatBaseUrl(Uri instance) {
        var path = instance.AbsolutePath.TrimEnd('/');
        return string.IsNullOrEmpty(path) || path == "/"
            ? $"{instance.Scheme}://{instance.Authority}"
            : $"{instance.Scheme}://{instance.Authority}{path}";
    }
}

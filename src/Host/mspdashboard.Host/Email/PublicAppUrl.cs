using mspdashboard.Identity.Contracts;

namespace mspdashboard.Host.Email;

public sealed class PublicAppUrl : IPublicAppUrl {
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public PublicAppUrl(IConfiguration configuration, IHttpContextAccessor httpContextAccessor) {
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
    }

    public string GetBaseUrl() {
        var configured = FirstNonEmpty(
            _configuration["App:PublicBaseUrl"],
            _configuration["PUBLIC_BASE_URL"]);
        if (!string.IsNullOrWhiteSpace(configured)) {
            return configured.Trim().TrimEnd('/');
        }

        var request = _httpContextAccessor.HttpContext?.Request;
        if (request is not null && request.Host.HasValue) {
            return $"{request.Scheme}://{request.Host.Value}".TrimEnd('/');
        }

        return "http://localhost:5000";
    }

    private static string? FirstNonEmpty(params string?[] values) {
        foreach (var value in values) {
            if (!string.IsNullOrWhiteSpace(value)) {
                return value;
            }
        }

        return null;
    }
}

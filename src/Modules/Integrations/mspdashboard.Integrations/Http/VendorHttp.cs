using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace mspdashboard.Integrations.Http;

public sealed record VendorHttpResult(
    bool Reached,
    HttpStatusCode Status,
    string Body,
    string? FailureCode,
    string? Message) {
    public bool IsSuccess => Reached && (int)Status is >= 200 and < 300;
}

/// <summary>
/// Shared outbound HTTP for first-wave vendor calls. Does not log request bodies or secrets.
/// </summary>
public sealed class VendorHttp {
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<VendorHttp> _logger;

    public VendorHttp(IHttpClientFactory httpClientFactory, ILogger<VendorHttp> logger) {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public HttpClient Create(string clientName) => _httpClientFactory.CreateClient(clientName);

    public async Task<VendorHttpResult> SendAsync(
        HttpClient http,
        HttpRequestMessage request,
        string vendor,
        string host,
        string action,
        CancellationToken cancellationToken) {
        HttpResponseMessage response;
        try {
            response = await http.SendAsync(request, cancellationToken);
        } catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) {
            return new VendorHttpResult(
                false,
                0,
                string.Empty,
                $"{action}_timeout",
                $"Timed out {action} {vendor} at {host}.");
        } catch (HttpRequestException ex) {
            return new VendorHttpResult(
                false,
                0,
                string.Empty,
                $"{action}_unreachable",
                $"Could not reach {vendor} at {host}: {ex.Message}");
        }

        using (response) {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode) {
                _logger.LogWarning(
                    "{Vendor} {Action} failed | host={Host} status={Status} bodyBytes={BodyBytes}",
                    vendor,
                    action,
                    host,
                    (int)response.StatusCode,
                    body.Length);
            }

            return new VendorHttpResult(true, response.StatusCode, body, null, null);
        }
    }

    public static bool LooksLikeJson(string body) {
        if (string.IsNullOrWhiteSpace(body)) {
            return false;
        }

        var trimmed = body.TrimStart();
        return trimmed.StartsWith('{') || trimmed.StartsWith('[');
    }

    public static string? TryReadOAuthError(string body) {
        if (!LooksLikeJson(body)) {
            return null;
        }

        try {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var error) &&
                error.ValueKind == JsonValueKind.String) {
                return error.GetString();
            }
        } catch (JsonException) {
            return null;
        }

        return null;
    }

    public static string? TryReadOAuthErrorDescription(string body) {
        if (!LooksLikeJson(body)) {
            return null;
        }

        try {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error_description", out var description) &&
                description.ValueKind == JsonValueKind.String) {
                return description.GetString();
            }
        } catch (JsonException) {
            return null;
        }

        return null;
    }

    public static string? TryReadAccessToken(string body) {
        if (!LooksLikeJson(body)) {
            return null;
        }

        try {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("access_token", out var token) &&
                token.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(token.GetString())) {
                return token.GetString();
            }
        } catch (JsonException) {
            return null;
        }

        return null;
    }

    public static string? TryReadRefreshToken(string body) {
        if (!LooksLikeJson(body)) {
            return null;
        }

        try {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("refresh_token", out var token) &&
                token.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(token.GetString())) {
                return token.GetString();
            }
        } catch (JsonException) {
            return null;
        }

        return null;
    }

    public static int? TryReadExpiresIn(string body) {
        if (!LooksLikeJson(body)) {
            return null;
        }

        try {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("expires_in", out var expires) &&
                expires.TryGetInt32(out var seconds)) {
                return seconds;
            }
        } catch (JsonException) {
            return null;
        }

        return null;
    }
}

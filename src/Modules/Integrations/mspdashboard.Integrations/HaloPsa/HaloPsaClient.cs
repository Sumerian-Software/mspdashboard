using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using mspdashboard.Integrations.Sync;
using mspdashboard.Integrations.Vendors;

namespace mspdashboard.Integrations.HaloPsa;

/// <summary>
/// Unattended HaloPSA access using only a Halo API application's client id and secret.
/// Token request matches Sumerian-Software/halopsa-mcp client-credentials:
/// POST {url}/auth/token?tenant={tenant} with grant_type=client_credentials.
/// Reads use Bearer plus the same tenant query. No user login, authorization code, or refresh token.
/// </summary>
public sealed class HaloPsaClient {
    public const string HttpClientName = "halopsa";
    /// <summary>
    /// Read-only ticket scope used by halopsa-mcp TriggerTicketReader for unattended reads.
    /// </summary>
    internal const string TicketReadScope = "read:tickets";
    /// <summary>
    /// Read-only customer and asset scopes for the estate snapshot. Still client id and secret only.
    /// </summary>
    internal const string SnapshotReadScope = "read:customers read:assets";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<HaloPsaClient> _logger;

    public HaloPsaClient(IHttpClientFactory httpClientFactory, ILogger<HaloPsaClient> logger) {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<HaloPsaCheckResult> CheckConnectionAsync(
        string instanceUrl,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken) {
        if (!TryNormalizeInstanceUrl(instanceUrl, out var instance, out var urlError)) {
            return HaloPsaCheckResult.Failure("invalid_instance_url", urlError);
        }

        if (!TryGetTenant(instance, out var tenant, out var tenantError)) {
            return HaloPsaCheckResult.Failure("invalid_instance_url", tenantError);
        }

        var http = _httpClientFactory.CreateClient(HttpClientName);
        var tokenResult = await RequestTokenAsync(
            http, instance, tenant, clientId, clientSecret, TicketReadScope, cancellationToken);
        if (!tokenResult.Succeeded) {
            return tokenResult.Failure!;
        }

        return await ReadTicketsAsync(http, instance, tenant, tokenResult.AccessToken!, cancellationToken);
    }

    public async Task<VendorSyncResult> SyncAsync(
        string instanceUrl,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken) {
        if (!TryNormalizeInstanceUrl(instanceUrl, out var instance, out var urlError)) {
            return VendorSyncResult.Failure("invalid_instance_url", urlError);
        }

        if (!TryGetTenant(instance, out var tenant, out var tenantError)) {
            return VendorSyncResult.Failure("invalid_instance_url", tenantError);
        }

        var http = _httpClientFactory.CreateClient(HttpClientName);
        var tokenResult = await RequestTokenAsync(
            http, instance, tenant, clientId, clientSecret, SnapshotReadScope, cancellationToken);
        if (!tokenResult.Succeeded) {
            return VendorSyncResult.Failure(
                tokenResult.Failure!.FailureCode ?? "token_failed",
                tokenResult.Failure.Message);
        }

        var records = new List<SyncedDraft>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (resource, path, collection) in new[] {
                     ("clients", "/api/Client", "clients"),
                     ("users", "/api/Users", "users"),
                     ("assets", "/api/Asset", "assets")
                 }) {
            var pulled = await PullPagedAsync(
                http, instance, tenant, tokenResult.AccessToken!, resource, path, collection, cancellationToken);
            if (pulled.Failure is not null) {
                return VendorSyncResult.Failure(pulled.Failure.FailureCode!, pulled.Failure.Message);
            }

            counts[resource] = pulled.Records.Count;
            records.AddRange(pulled.Records);
        }

        return VendorSyncResult.Success("HaloPSA", counts, records);
    }

    internal static bool TryNormalizeInstanceUrl(
        string instanceUrl,
        out Uri instance,
        out string error) {
        instance = null!;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(instanceUrl)) {
            error = "HaloPSA instance URL is required.";
            return false;
        }

        var trimmed = instanceUrl.Trim().TrimEnd('/');
        if (trimmed.EndsWith("/api", StringComparison.OrdinalIgnoreCase)) {
            trimmed = trimmed[..^4].TrimEnd('/');
        }

        if (trimmed.EndsWith("/auth", StringComparison.OrdinalIgnoreCase)) {
            trimmed = trimmed[..^5].TrimEnd('/');
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
            string.IsNullOrWhiteSpace(uri.Host) ||
            !string.IsNullOrEmpty(uri.UserInfo)) {
            error = "HaloPSA instance URL must be an absolute http or https URL.";
            return false;
        }

        instance = uri;
        return true;
    }

    /// <summary>
    /// Same tenant extraction as halopsa-mcp HaloPsaConfig.GetTenant: the first host label.
    /// </summary>
    internal static bool TryGetTenant(Uri instance, out string tenant, out string error) {
        tenant = string.Empty;
        error = string.Empty;
        var parts = instance.Host.Split('.');
        if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[0])) {
            error = $"Cannot extract tenant from URL: {instance}";
            return false;
        }

        tenant = parts[0];
        return true;
    }

    private async Task<TokenRequestResult> RequestTokenAsync(
        HttpClient http,
        Uri instance,
        string tenant,
        string clientId,
        string clientSecret,
        string scope,
        CancellationToken cancellationToken) {
        var tokenUrl = $"{FormatBaseUrl(instance)}/auth/token?tenant={Uri.EscapeDataString(tenant)}";
        var parameters = new Dictionary<string, string> {
            ["grant_type"] = "client_credentials",
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["scope"] = scope
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, tokenUrl) {
            Content = new FormUrlEncodedContent(parameters)
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response;
        try {
            response = await http.SendAsync(request, cancellationToken);
        } catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) {
            return TokenRequestResult.Fail(HaloPsaCheckResult.Failure(
                "token_timeout",
                $"Timed out requesting a HaloPSA token from {instance.Host}."));
        } catch (HttpRequestException ex) {
            return TokenRequestResult.Fail(HaloPsaCheckResult.Failure(
                "token_unreachable",
                $"Could not reach HaloPSA token endpoint at {instance.Host}: {ex.Message}"));
        }

        using (response) {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode) {
                _logger.LogWarning(
                    "HaloPSA token request failed | host={Host} status={Status} bodyBytes={BodyBytes}",
                    instance.Host,
                    (int)response.StatusCode,
                    body.Length);
                return TokenRequestResult.Fail(MapTokenFailure(instance.Host, response.StatusCode, body));
            }

            if (!LooksLikeJson(body)) {
                return TokenRequestResult.Fail(HaloPsaCheckResult.Failure(
                    "token_not_json",
                    $"HaloPSA token endpoint at {instance.Host} did not return JSON. Check the instance URL."));
            }

            try {
                using var doc = JsonDocument.Parse(body);
                if (!doc.RootElement.TryGetProperty("access_token", out var tokenElement) ||
                    tokenElement.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(tokenElement.GetString())) {
                    return TokenRequestResult.Fail(HaloPsaCheckResult.Failure(
                        "token_missing",
                        "HaloPSA token response did not include an access token."));
                }

                return TokenRequestResult.Ok(tokenElement.GetString()!);
            } catch (JsonException) {
                return TokenRequestResult.Fail(HaloPsaCheckResult.Failure(
                    "token_not_json",
                    $"HaloPSA token endpoint at {instance.Host} did not return JSON. Check the instance URL."));
            }
        }
    }

    private async Task<HaloPsaCheckResult> ReadTicketsAsync(
        HttpClient http,
        Uri instance,
        string tenant,
        string accessToken,
        CancellationToken cancellationToken) {
        var url = BuildApiUrl(instance, "/api/Tickets", tenant, new Dictionary<string, string> {
            ["count"] = "1",
            ["pageinate"] = "true",
            ["page_no"] = "1",
            ["page_size"] = "1"
        });

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response;
        try {
            response = await http.SendAsync(request, cancellationToken);
        } catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) {
            return HaloPsaCheckResult.Failure(
                "read_timeout",
                $"Timed out reading HaloPSA tickets from {instance.Host}.");
        } catch (HttpRequestException ex) {
            return HaloPsaCheckResult.Failure(
                "read_unreachable",
                $"Could not reach HaloPSA API at {instance.Host}: {ex.Message}");
        }

        using (response) {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized) {
                return HaloPsaCheckResult.Failure(
                    "read_unauthorized",
                    "HaloPSA rejected the access token on the ticket read.");
            }

            if (response.StatusCode == HttpStatusCode.Forbidden) {
                return HaloPsaCheckResult.Failure(
                    "read_forbidden",
                    "HaloPSA denied the ticket read. Grant ticket read permission to the API application.");
            }

            if (!response.IsSuccessStatusCode) {
                return HaloPsaCheckResult.Failure(
                    "read_failed",
                    $"HaloPSA ticket read failed with HTTP {(int)response.StatusCode}.");
            }

            if (!LooksLikeJson(body)) {
                return HaloPsaCheckResult.Failure(
                    "read_not_json",
                    "HaloPSA ticket read did not return JSON.");
            }

            var liveFact = "HaloPSA ticket read succeeded.";
            try {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("record_count", out var count) &&
                    count.TryGetInt32(out var recordCount)) {
                    liveFact = $"HaloPSA reported {recordCount} ticket(s).";
                } else if (doc.RootElement.ValueKind == JsonValueKind.Array) {
                    liveFact = $"HaloPSA returned {doc.RootElement.GetArrayLength()} ticket(s) in the first page.";
                } else if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                           doc.RootElement.TryGetProperty("tickets", out var tickets) &&
                           tickets.ValueKind == JsonValueKind.Array) {
                    liveFact = $"HaloPSA returned {tickets.GetArrayLength()} ticket(s) in the first page.";
                }
            } catch (JsonException) {
                return HaloPsaCheckResult.Failure(
                    "read_not_json",
                    "HaloPSA ticket read did not return JSON.");
            }

            return HaloPsaCheckResult.Success(liveFact);
        }
    }

    private async Task<(HaloPsaCheckResult? Failure, List<SyncedDraft> Records)> PullPagedAsync(
        HttpClient http,
        Uri instance,
        string tenant,
        string accessToken,
        string resource,
        string path,
        string collection,
        CancellationToken cancellationToken) {
        var records = new List<SyncedDraft>();
        var page = 1;
        while (records.Count < SyncSupport.MaxRecords) {
            var url = BuildApiUrl(instance, path, tenant, new Dictionary<string, string> {
                ["pageinate"] = "true",
                ["page_no"] = page.ToString(),
                ["page_size"] = SyncSupport.PageSize.ToString()
            });

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            HttpResponseMessage response;
            try {
                response = await http.SendAsync(request, cancellationToken);
            } catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) {
                return (HaloPsaCheckResult.Failure(
                    "read_timeout",
                    $"Timed out reading HaloPSA {resource} from {instance.Host}."), []);
            } catch (HttpRequestException ex) {
                return (HaloPsaCheckResult.Failure(
                    "read_unreachable",
                    $"Could not reach HaloPSA API at {instance.Host}: {ex.Message}"), []);
            }

            using (response) {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                if (response.StatusCode == HttpStatusCode.Unauthorized) {
                    return (HaloPsaCheckResult.Failure(
                        "read_unauthorized",
                        "HaloPSA rejected the access token on the estate read."), []);
                }

                if (response.StatusCode == HttpStatusCode.Forbidden) {
                    return (HaloPsaCheckResult.Failure(
                        "read_forbidden",
                        "HaloPSA denied the estate read. Grant customer and asset read permission to the API application."), []);
                }

                if (!response.IsSuccessStatusCode) {
                    return (HaloPsaCheckResult.Failure(
                        "read_failed",
                        $"HaloPSA {resource} read failed with HTTP {(int)response.StatusCode}."), []);
                }

                if (!LooksLikeJson(body)) {
                    return (HaloPsaCheckResult.Failure(
                        "read_not_json",
                        $"HaloPSA {resource} read did not return JSON."), []);
                }

                List<JsonElement> items;
                try {
                    using var doc = JsonDocument.Parse(body);
                    items = SyncSupport.ReadItems(doc.RootElement, collection);
                } catch (JsonException) {
                    return (HaloPsaCheckResult.Failure(
                        "read_not_json",
                        $"HaloPSA {resource} read did not return JSON."), []);
                }

                if (items.Count == 0) {
                    break;
                }

                foreach (var item in items) {
                    if (records.Count >= SyncSupport.MaxRecords) {
                        break;
                    }

                    records.Add(new SyncedDraft(
                        resource,
                        SyncSupport.ExternalId(item, records.Count),
                        SyncSupport.DisplayName(item),
                        SyncSupport.SanitizePayload(item)));
                }

                if (items.Count < SyncSupport.PageSize) {
                    break;
                }

                page++;
            }
        }

        return (null, records);
    }

    /// <summary>
    /// Same read URL shape as halopsa-mcp HaloPsaClient.BuildUrl: path plus tenant query.
    /// </summary>
    internal static string BuildApiUrl(
        Uri instance,
        string endpoint,
        string tenant,
        Dictionary<string, string>? queryParams) {
        var url = $"{FormatBaseUrl(instance)}{endpoint}";
        var query = new List<string> { $"tenant={Uri.EscapeDataString(tenant)}" };
        if (queryParams is not null) {
            query.AddRange(queryParams.Select(kvp =>
                $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));
        }

        return url + "?" + string.Join("&", query);
    }

    private static string FormatBaseUrl(Uri instance) {
        var path = instance.AbsolutePath.TrimEnd('/');
        return string.IsNullOrEmpty(path) || path == "/"
            ? $"{instance.Scheme}://{instance.Authority}"
            : $"{instance.Scheme}://{instance.Authority}{path}";
    }

    private static HaloPsaCheckResult MapTokenFailure(string host, HttpStatusCode status, string body) {
        var oauthError = TryReadOAuthError(body);
        if (!string.IsNullOrWhiteSpace(oauthError)) {
            if (string.Equals(oauthError, "invalid_client", StringComparison.OrdinalIgnoreCase)) {
                return HaloPsaCheckResult.Failure(
                    "invalid_client",
                    "HaloPSA rejected the client id or client secret (invalid_client).");
            }

            if (string.Equals(oauthError, "invalid_scope", StringComparison.OrdinalIgnoreCase)) {
                return HaloPsaCheckResult.Failure(
                    "invalid_scope",
                    "HaloPSA rejected the requested API scope (invalid_scope).");
            }

            return HaloPsaCheckResult.Failure(
                oauthError,
                $"HaloPSA token request failed: {oauthError}.");
        }

        if (!LooksLikeJson(body)) {
            return HaloPsaCheckResult.Failure(
                "token_not_json",
                $"HaloPSA token endpoint at {host} returned HTTP {(int)status} without JSON. Check the instance URL.");
        }

        return HaloPsaCheckResult.Failure(
            "token_failed",
            $"HaloPSA token request failed with HTTP {(int)status}.");
    }

    private static string? TryReadOAuthError(string body) {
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

    private static bool LooksLikeJson(string body) {
        if (string.IsNullOrWhiteSpace(body)) {
            return false;
        }

        var trimmed = body.TrimStart();
        return trimmed.StartsWith('{') || trimmed.StartsWith('[');
    }

    private sealed record TokenRequestResult(bool Succeeded, string? AccessToken, HaloPsaCheckResult? Failure) {
        public static TokenRequestResult Ok(string accessToken) => new(true, accessToken, null);

        public static TokenRequestResult Fail(HaloPsaCheckResult failure) => new(false, null, failure);
    }
}

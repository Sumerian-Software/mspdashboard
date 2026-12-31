using System.Net.Http.Headers;
using System.Text.Json;
using mspdashboard.Integrations.Http;
using mspdashboard.Integrations.Sync;

namespace mspdashboard.Integrations.Vendors.NinjaOne;

/// <summary>
/// Unattended NinjaOne access with machine-to-machine client credentials.
/// Token: POST {instance}/ws/oauth/token grant_type=client_credentials scope=monitoring.
/// Reads use /api/v2, falling back to /v2 when the instance returns 404.
/// </summary>
public sealed class NinjaOneClient {
    public const string HttpClientName = "ninjaone";
    internal const string MonitoringScope = "monitoring";

    private readonly VendorHttp _http;

    public NinjaOneClient(VendorHttp http) {
        _http = http;
    }

    public async Task<VendorCallResult> CheckAsync(
        string instanceUrl,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken) {
        var session = await OpenAsync(instanceUrl, clientId, clientSecret, cancellationToken);
        if (session.Failure is not null) {
            return session.Failure;
        }

        var read = await GetJsonAsync(session, "/organizations?pageSize=1", cancellationToken);
        if (read.Failure is not null) {
            return read.Failure;
        }

        var count = CountItems(read.Root);
        return VendorCallResult.Success("NinjaOne", $"NinjaOne organization read succeeded ({count} in the first page).");
    }

    public async Task<VendorSyncResult> SyncAsync(
        string instanceUrl,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken) {
        var session = await OpenAsync(instanceUrl, clientId, clientSecret, cancellationToken);
        if (session.Failure is not null) {
            return VendorSyncResult.Failure(session.Failure.FailureCode!, session.Failure.Message);
        }

        var records = new List<SyncedDraft>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var (resource, path) in new[] {
                     ("organizations", "/organizations"),
                     ("devices", "/devices"),
                     ("alerts", "/alerts")
                 }) {
            var pulled = await PullPagedAsync(session, resource, path, cancellationToken);
            if (pulled.Failure is not null) {
                return VendorSyncResult.Failure(pulled.Failure.FailureCode!, pulled.Failure.Message);
            }

            counts[resource] = pulled.Records.Count;
            records.AddRange(pulled.Records);
        }

        return VendorSyncResult.Success("NinjaOne", counts, records);
    }

    internal static bool TryNormalizeInstanceUrl(string instanceUrl, out Uri instance, out string error) {
        return UrlRules.TryNormalizeAbsoluteHttpUrl(instanceUrl, "NinjaOne instance URL", out instance, out error);
    }

    private async Task<NinjaSession> OpenAsync(
        string instanceUrl,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken) {
        if (!TryNormalizeInstanceUrl(instanceUrl, out var instance, out var urlError)) {
            return NinjaSession.Fail(VendorCallResult.Failure("invalid_instance_url", urlError));
        }

        var http = _http.Create(HttpClientName);
        var tokenUrl = $"{UrlRules.FormatBaseUrl(instance)}/ws/oauth/token";
        using var request = new HttpRequestMessage(HttpMethod.Post, tokenUrl) {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["scope"] = MonitoringScope
            })
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var response = await _http.SendAsync(http, request, "NinjaOne", instance.Host, "token", cancellationToken);
        if (!response.Reached) {
            return NinjaSession.Fail(VendorCallResult.Failure(response.FailureCode!, response.Message!));
        }

        if (!response.IsSuccess) {
            var oauthError = VendorHttp.TryReadOAuthError(response.Body);
            if (string.Equals(oauthError, "invalid_client", StringComparison.OrdinalIgnoreCase) ||
                response.Body.Contains("Client app not exist", StringComparison.OrdinalIgnoreCase)) {
                return NinjaSession.Fail(VendorCallResult.Failure(
                    "invalid_client",
                    "NinjaOne rejected the client id or client secret."));
            }

            if (!string.IsNullOrWhiteSpace(oauthError)) {
                return NinjaSession.Fail(VendorCallResult.Failure(
                    oauthError,
                    $"NinjaOne token request failed: {oauthError}."));
            }

            return NinjaSession.Fail(VendorCallResult.Failure(
                "token_failed",
                $"NinjaOne token request failed with HTTP {(int)response.Status}."));
        }

        var token = VendorHttp.TryReadAccessToken(response.Body);
        if (token is null) {
            return NinjaSession.Fail(VendorCallResult.Failure(
                "token_missing",
                "NinjaOne token response did not include an access token."));
        }

        return NinjaSession.Ok(http, instance, token);
    }

    private async Task<(VendorCallResult? Failure, JsonElement Root)> GetJsonAsync(
        NinjaSession session,
        string relativePath,
        CancellationToken cancellationToken) {
        VendorCallResult? lastFailure = null;
        foreach (var prefix in new[] { "/api/v2", "/v2" }) {
            var url = $"{UrlRules.FormatBaseUrl(session.Instance!)}{prefix}{relativePath}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await _http.SendAsync(
                session.Http!, request, "NinjaOne", session.Instance!.Host, "read", cancellationToken);
            if (!response.Reached) {
                return (VendorCallResult.Failure(response.FailureCode!, response.Message!), default);
            }

            if (response.Status == System.Net.HttpStatusCode.NotFound && prefix == "/api/v2") {
                lastFailure = VendorCallResult.Failure(
                    "read_not_found",
                    "NinjaOne returned HTTP 404 for the API path.");
                continue;
            }

            if (response.Status == System.Net.HttpStatusCode.Unauthorized) {
                return (VendorCallResult.Failure("read_unauthorized", "NinjaOne rejected the access token."), default);
            }

            if (response.Status == System.Net.HttpStatusCode.Forbidden) {
                return (VendorCallResult.Failure(
                    "read_forbidden",
                    "NinjaOne denied the read. Grant the monitoring scope to the API application."), default);
            }

            if (!response.IsSuccess) {
                return (VendorCallResult.Failure(
                    "read_failed",
                    $"NinjaOne read failed with HTTP {(int)response.Status}."), default);
            }

            if (!VendorHttp.LooksLikeJson(response.Body)) {
                return (VendorCallResult.Failure("read_not_json", "NinjaOne read did not return JSON."), default);
            }

            try {
                using var doc = JsonDocument.Parse(response.Body);
                return (null, doc.RootElement.Clone());
            } catch (JsonException) {
                return (VendorCallResult.Failure("read_not_json", "NinjaOne read did not return JSON."), default);
            }
        }

        return (lastFailure ?? VendorCallResult.Failure("read_failed", "NinjaOne read failed."), default);
    }

    private async Task<(VendorCallResult? Failure, List<SyncedDraft> Records)> PullPagedAsync(
        NinjaSession session,
        string resource,
        string path,
        CancellationToken cancellationToken) {
        var records = new List<SyncedDraft>();
        int? after = null;
        while (records.Count < SyncSupport.MaxRecords) {
            var query = $"{path}?pageSize={SyncSupport.PageSize}";
            if (after is not null) {
                query += $"&after={after.Value}";
            }

            var read = await GetJsonAsync(session, query, cancellationToken);
            if (read.Failure is not null) {
                return (read.Failure, records);
            }

            var items = SyncSupport.ReadItems(read.Root, resource, "results", "items");
            if (items.Count == 0) {
                break;
            }

            foreach (var item in items) {
                records.Add(new SyncedDraft(
                    resource,
                    SyncSupport.ExternalId(item, records.Count),
                    SyncSupport.DisplayName(item),
                    SyncSupport.SanitizePayload(item)));
                if (records.Count >= SyncSupport.MaxRecords) {
                    break;
                }
            }

            if (items.Count < SyncSupport.PageSize) {
                break;
            }

            if (TryLastId(items[^1], out var lastId)) {
                after = lastId;
            } else {
                break;
            }
        }

        return (null, records);
    }

    private static int CountItems(JsonElement root) {
        return SyncSupport.ReadItems(root, "organizations", "results", "items").Count;
    }

    private static bool TryLastId(JsonElement item, out int id) {
        id = 0;
        if (item.ValueKind == JsonValueKind.Object &&
            item.TryGetProperty("id", out var property) &&
            property.TryGetInt32(out id)) {
            return true;
        }

        return false;
    }

    private sealed record NinjaSession(
        HttpClient? Http,
        Uri? Instance,
        string? AccessToken,
        VendorCallResult? Failure) {
        public static NinjaSession Ok(HttpClient http, Uri instance, string token) =>
            new(http, instance, token, null);

        public static NinjaSession Fail(VendorCallResult failure) =>
            new(null, null, null, failure);
    }
}

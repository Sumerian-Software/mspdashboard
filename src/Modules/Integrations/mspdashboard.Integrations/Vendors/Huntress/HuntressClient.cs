using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using mspdashboard.Integrations.Http;
using mspdashboard.Integrations.Sync;

namespace mspdashboard.Integrations.Vendors.Huntress;

/// <summary>
/// Unattended Huntress access with an API key and secret as HTTP Basic.
/// </summary>
public sealed class HuntressClient {
    public const string HttpClientName = "huntress";
    public const string DefaultApiBaseUrl = "https://api.huntress.io";

    private readonly VendorHttp _http;

    public HuntressClient(VendorHttp http) {
        _http = http;
    }

    public async Task<VendorCallResult> CheckAsync(
        string apiBaseUrl,
        string apiKey,
        string apiSecret,
        CancellationToken cancellationToken) {
        var session = Open(apiBaseUrl, apiKey, apiSecret);
        if (session.Failure is not null) {
            return session.Failure;
        }

        var read = await GetAsync(session, "/v1/account", cancellationToken);
        if (read.Failure is not null && read.Failure.FailureCode == "read_not_found") {
            read = await GetAsync(session, "/v1/organizations?limit=1", cancellationToken);
        }

        if (read.Failure is not null) {
            return read.Failure;
        }

        return VendorCallResult.Success("Huntress", "Huntress account read succeeded.");
    }

    public async Task<VendorSyncResult> SyncAsync(
        string apiBaseUrl,
        string apiKey,
        string apiSecret,
        CancellationToken cancellationToken) {
        var session = Open(apiBaseUrl, apiKey, apiSecret);
        if (session.Failure is not null) {
            return VendorSyncResult.Failure(session.Failure.FailureCode!, session.Failure.Message);
        }

        var records = new List<SyncedDraft>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (resource, path) in new[] {
                     ("organizations", "/v1/organizations"),
                     ("agents", "/v1/agents"),
                     ("incidentReports", "/v1/incident_reports")
                 }) {
            var pulled = await PullAsync(session, resource, path, cancellationToken);
            if (pulled.Failure is not null) {
                return VendorSyncResult.Failure(pulled.Failure.FailureCode!, pulled.Failure.Message);
            }

            counts[resource] = pulled.Records.Count;
            records.AddRange(pulled.Records);
        }

        return VendorSyncResult.Success("Huntress", counts, records);
    }

    internal static bool TryNormalizeApiBaseUrl(string? apiBaseUrl, out Uri uri, out string error) {
        var value = string.IsNullOrWhiteSpace(apiBaseUrl) ? DefaultApiBaseUrl : apiBaseUrl;
        return UrlRules.TryNormalizeAbsoluteHttpUrl(value, "Huntress API URL", out uri, out error);
    }

    private HuntressSession Open(string apiBaseUrl, string apiKey, string apiSecret) {
        if (!TryNormalizeApiBaseUrl(apiBaseUrl, out var uri, out var error)) {
            return HuntressSession.Fail(VendorCallResult.Failure("invalid_api_url", error));
        }

        var http = _http.Create(HttpClientName);
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{apiKey}:{apiSecret}"));
        return HuntressSession.Ok(http, uri, basic);
    }

    private async Task<(VendorCallResult? Failure, JsonElement Root)> GetAsync(
        HuntressSession session,
        string path,
        CancellationToken cancellationToken) {
        var url = $"{UrlRules.FormatBaseUrl(session.Base!)}{path}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", session.Basic);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var response = await _http.SendAsync(
            session.Http!, request, "Huntress", session.Base!.Host, "read", cancellationToken);
        if (!response.Reached) {
            return (VendorCallResult.Failure(response.FailureCode!, response.Message!), default);
        }

        if (response.Status == System.Net.HttpStatusCode.Unauthorized) {
            return (VendorCallResult.Failure(
                "invalid_credentials",
                "Huntress rejected the API key or secret."), default);
        }

        if (response.Status == System.Net.HttpStatusCode.Forbidden) {
            return (VendorCallResult.Failure("read_forbidden", "Huntress denied the read."), default);
        }

        if (response.Status == System.Net.HttpStatusCode.NotFound) {
            return (VendorCallResult.Failure("read_not_found", "Huntress returned HTTP 404."), default);
        }

        if (!response.IsSuccess) {
            return (VendorCallResult.Failure(
                "read_failed",
                $"Huntress read failed with HTTP {(int)response.Status}."), default);
        }

        if (!VendorHttp.LooksLikeJson(response.Body)) {
            return (VendorCallResult.Failure("read_not_json", "Huntress read did not return JSON."), default);
        }

        try {
            using var doc = JsonDocument.Parse(response.Body);
            return (null, doc.RootElement.Clone());
        } catch (JsonException) {
            return (VendorCallResult.Failure("read_not_json", "Huntress read did not return JSON."), default);
        }
    }

    private async Task<(VendorCallResult? Failure, List<SyncedDraft> Records)> PullAsync(
        HuntressSession session,
        string resource,
        string path,
        CancellationToken cancellationToken) {
        var records = new List<SyncedDraft>();
        string? pageToken = null;
        var collection = resource switch {
            "organizations" => "organizations",
            "agents" => "agents",
            _ => "incident_reports"
        };

        while (records.Count < SyncSupport.MaxRecords) {
            var url = $"{path}?limit={SyncSupport.PageSize}";
            if (!string.IsNullOrWhiteSpace(pageToken)) {
                url += $"&page_token={Uri.EscapeDataString(pageToken)}";
            }

            var read = await GetAsync(session, url, cancellationToken);
            if (read.Failure is not null) {
                return (read.Failure, records);
            }

            var items = SyncSupport.ReadItems(read.Root, collection, "data");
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

            pageToken = null;
            if (read.Root.ValueKind == JsonValueKind.Object &&
                read.Root.TryGetProperty("pagination", out var pagination) &&
                pagination.TryGetProperty("next_page_token", out var token) &&
                token.ValueKind == JsonValueKind.String) {
                pageToken = token.GetString();
            }

            if (string.IsNullOrWhiteSpace(pageToken) || items.Count < SyncSupport.PageSize) {
                break;
            }
        }

        return (null, records);
    }

    private sealed record HuntressSession(HttpClient? Http, Uri? Base, string? Basic, VendorCallResult? Failure) {
        public static HuntressSession Ok(HttpClient http, Uri uri, string basic) => new(http, uri, basic, null);
        public static HuntressSession Fail(VendorCallResult failure) => new(null, null, null, failure);
    }
}

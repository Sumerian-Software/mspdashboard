using System.Net.Http.Headers;
using System.Text.Json;
using mspdashboard.Integrations.Http;
using mspdashboard.Integrations.Sync;

namespace mspdashboard.Integrations.Vendors.ItGlue;

/// <summary>
/// Unattended IT Glue access with an API key in x-api-key.
/// First sync reads organization, configuration, and contact metadata only. Password resources are not requested.
/// </summary>
public sealed class ItGlueClient {
    public const string HttpClientName = "itglue";
    public const string DefaultApiBaseUrl = "https://api.itglue.com";

    private readonly VendorHttp _http;

    public ItGlueClient(VendorHttp http) {
        _http = http;
    }

    public async Task<VendorCallResult> CheckAsync(
        string apiBaseUrl,
        string apiKey,
        CancellationToken cancellationToken) {
        var session = Open(apiBaseUrl, apiKey);
        if (session.Failure is not null) {
            return session.Failure;
        }

        var read = await GetAsync(session, "/organizations?page[size]=1&page[number]=1", cancellationToken);
        if (read.Failure is not null) {
            return read.Failure;
        }

        var count = SyncSupport.ReadItems(read.Root, "data").Count;
        return VendorCallResult.Success("IT Glue", $"IT Glue organization read succeeded ({count} in the first page).");
    }

    public async Task<VendorSyncResult> SyncAsync(
        string apiBaseUrl,
        string apiKey,
        CancellationToken cancellationToken) {
        var session = Open(apiBaseUrl, apiKey);
        if (session.Failure is not null) {
            return VendorSyncResult.Failure(session.Failure.FailureCode!, session.Failure.Message);
        }

        var records = new List<SyncedDraft>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (resource, path) in new[] {
                     ("organizations", "/organizations"),
                     ("configurations", "/configurations"),
                     ("contacts", "/contacts")
                 }) {
            var pulled = await PullAsync(session, resource, path, cancellationToken);
            if (pulled.Failure is not null) {
                return VendorSyncResult.Failure(pulled.Failure.FailureCode!, pulled.Failure.Message);
            }

            counts[resource] = pulled.Records.Count;
            records.AddRange(pulled.Records);
        }

        return VendorSyncResult.Success("IT Glue", counts, records);
    }

    internal static bool TryNormalizeApiBaseUrl(string? apiBaseUrl, out Uri uri, out string error) {
        var value = string.IsNullOrWhiteSpace(apiBaseUrl) ? DefaultApiBaseUrl : apiBaseUrl;
        return UrlRules.TryNormalizeAbsoluteHttpUrl(value, "IT Glue API URL", out uri, out error);
    }

    private ItGlueSession Open(string apiBaseUrl, string apiKey) {
        if (!TryNormalizeApiBaseUrl(apiBaseUrl, out var uri, out var error)) {
            return ItGlueSession.Fail(VendorCallResult.Failure("invalid_api_url", error));
        }

        return ItGlueSession.Ok(_http.Create(HttpClientName), uri, apiKey);
    }

    private async Task<(VendorCallResult? Failure, JsonElement Root)> GetAsync(
        ItGlueSession session,
        string path,
        CancellationToken cancellationToken) {
        var url = $"{UrlRules.FormatBaseUrl(session.Base!)}{path}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("x-api-key", session.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.api+json"));

        var response = await _http.SendAsync(
            session.Http!, request, "IT Glue", session.Base!.Host, "read", cancellationToken);
        if (!response.Reached) {
            return (VendorCallResult.Failure(response.FailureCode!, response.Message!), default);
        }

        if (response.Status is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden) {
            return (VendorCallResult.Failure(
                "invalid_credentials",
                "IT Glue rejected the API key. The API is available to partners on the current Enterprise plan."), default);
        }

        if (!response.IsSuccess) {
            return (VendorCallResult.Failure(
                "read_failed",
                $"IT Glue read failed with HTTP {(int)response.Status}."), default);
        }

        if (!VendorHttp.LooksLikeJson(response.Body)) {
            return (VendorCallResult.Failure("read_not_json", "IT Glue read did not return JSON."), default);
        }

        try {
            using var doc = JsonDocument.Parse(response.Body);
            return (null, doc.RootElement.Clone());
        } catch (JsonException) {
            return (VendorCallResult.Failure("read_not_json", "IT Glue read did not return JSON."), default);
        }
    }

    private async Task<(VendorCallResult? Failure, List<SyncedDraft> Records)> PullAsync(
        ItGlueSession session,
        string resource,
        string path,
        CancellationToken cancellationToken) {
        var records = new List<SyncedDraft>();
        var page = 1;
        while (records.Count < SyncSupport.MaxRecords) {
            var read = await GetAsync(
                session,
                $"{path}?page[size]={SyncSupport.PageSize}&page[number]={page}",
                cancellationToken);
            if (read.Failure is not null) {
                return (read.Failure, records);
            }

            var items = SyncSupport.ReadItems(read.Root, "data");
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

            page++;
        }

        return (null, records);
    }

    private sealed record ItGlueSession(HttpClient? Http, Uri? Base, string? ApiKey, VendorCallResult? Failure) {
        public static ItGlueSession Ok(HttpClient http, Uri uri, string apiKey) => new(http, uri, apiKey, null);
        public static ItGlueSession Fail(VendorCallResult failure) => new(null, null, null, failure);
    }
}

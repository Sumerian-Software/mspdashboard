using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using mspdashboard.Integrations.Http;
using mspdashboard.Integrations.Sync;

namespace mspdashboard.Integrations.Vendors.Autotask;

/// <summary>
/// Unattended Autotask PSA access with an API-only user, secret, and tracking identifier.
/// Zone discovery is unauthenticated. Queries are read-only POST /query calls.
/// </summary>
public sealed class AutotaskClient {
    public const string HttpClientName = "autotask";
    private const string ZoneDiscoveryHost = "webservices.autotask.net";

    private readonly VendorHttp _http;

    public AutotaskClient(VendorHttp http) {
        _http = http;
    }

    public async Task<(VendorCallResult Result, string? ZoneUrl)> CheckAsync(
        string username,
        string secret,
        string integrationCode,
        CancellationToken cancellationToken) {
        var session = await OpenAsync(username, secret, integrationCode, cancellationToken);
        if (session.Failure is not null) {
            return (session.Failure, session.ZoneUrl);
        }

        var read = await QueryAsync(session, "Companies", 1, cancellationToken);
        if (read.Failure is not null) {
            return (read.Failure, session.ZoneUrl);
        }

        var count = SyncSupport.ReadItems(read.Root, "items").Count;
        return (VendorCallResult.Success("Autotask PSA", $"Autotask company query succeeded ({count} in the first page)."), session.ZoneUrl);
    }

    public async Task<(VendorSyncResult Result, string? ZoneUrl)> SyncAsync(
        string username,
        string secret,
        string integrationCode,
        CancellationToken cancellationToken) {
        var session = await OpenAsync(username, secret, integrationCode, cancellationToken);
        if (session.Failure is not null) {
            return (VendorSyncResult.Failure(session.Failure.FailureCode!, session.Failure.Message), session.ZoneUrl);
        }

        var records = new List<SyncedDraft>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (resource, entity) in new[] {
                     ("tickets", "Tickets"),
                     ("companies", "Companies"),
                     ("contacts", "Contacts"),
                     ("contracts", "Contracts"),
                     ("billing", "Invoices")
                 }) {
            var pulled = await PullAsync(session, resource, entity, cancellationToken);
            if (pulled.Failure is not null) {
                return (VendorSyncResult.Failure(pulled.Failure.FailureCode!, pulled.Failure.Message), session.ZoneUrl);
            }

            counts[resource] = pulled.Records.Count;
            records.AddRange(pulled.Records);
        }

        return (VendorSyncResult.Success("Autotask PSA", counts, records), session.ZoneUrl);
    }

    private async Task<AutotaskSession> OpenAsync(
        string username,
        string secret,
        string integrationCode,
        CancellationToken cancellationToken) {
        var http = _http.Create(HttpClientName);
        var zoneUrl =
            $"https://{ZoneDiscoveryHost}/atservicesrest/v1.0/zoneInformation?user={Uri.EscapeDataString(username)}";
        using var zoneRequest = new HttpRequestMessage(HttpMethod.Get, zoneUrl);
        zoneRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var zoneResponse = await _http.SendAsync(
            http, zoneRequest, "Autotask PSA", ZoneDiscoveryHost, "zone", cancellationToken);
        if (!zoneResponse.Reached) {
            return AutotaskSession.Fail(VendorCallResult.Failure(zoneResponse.FailureCode!, zoneResponse.Message!));
        }

        if (!zoneResponse.IsSuccess || !VendorHttp.LooksLikeJson(zoneResponse.Body)) {
            var zoneMessage = zoneResponse.Body.Contains("could not be determined", StringComparison.OrdinalIgnoreCase)
                ? "Autotask could not determine a zone for that API username."
                : $"Autotask zone discovery failed with HTTP {(int)zoneResponse.Status}.";
            return AutotaskSession.Fail(VendorCallResult.Failure("zone_failed", zoneMessage));
        }

        string? discovered;
        try {
            using var doc = JsonDocument.Parse(zoneResponse.Body);
            discovered = doc.RootElement.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String
                ? url.GetString()
                : null;
        } catch (JsonException) {
            return AutotaskSession.Fail(VendorCallResult.Failure(
                "zone_not_json",
                "Autotask zone discovery did not return JSON."));
        }

        if (string.IsNullOrWhiteSpace(discovered)) {
            return AutotaskSession.Fail(VendorCallResult.Failure(
                "zone_missing",
                "Autotask zone discovery did not return a zone URL."));
        }

        if (!UrlRules.TryNormalizeAbsoluteHttpUrl(discovered, "Autotask zone URL", out var zone, out var zoneError)) {
            return AutotaskSession.Fail(VendorCallResult.Failure("zone_missing", zoneError));
        }

        return AutotaskSession.Ok(http, zone, username, secret, integrationCode);
    }

    private async Task<(VendorCallResult? Failure, JsonElement Root)> QueryAsync(
        AutotaskSession session,
        string entity,
        int maxRecords,
        CancellationToken cancellationToken) {
        var url = $"{UrlRules.FormatBaseUrl(session.Zone!).TrimEnd('/')}/v1.0/{entity}/query";
        using var request = new HttpRequestMessage(HttpMethod.Post, url) {
            Content = new StringContent(
                JsonSerializer.Serialize(new {
                    MaxRecords = maxRecords,
                    filter = new[] { new { op = "gte", field = "id", value = 0 } }
                }),
                Encoding.UTF8,
                "application/json")
        };
        request.Headers.TryAddWithoutValidation("UserName", session.Username);
        request.Headers.TryAddWithoutValidation("Secret", session.Secret);
        request.Headers.TryAddWithoutValidation("ApiIntegrationCode", session.IntegrationCode);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var response = await _http.SendAsync(
            session.Http!, request, "Autotask PSA", session.Zone!.Host, "read", cancellationToken);
        if (!response.Reached) {
            return (VendorCallResult.Failure(response.FailureCode!, response.Message!), default);
        }

        if (response.Status == System.Net.HttpStatusCode.Unauthorized) {
            return (VendorCallResult.Failure(
                "invalid_credentials",
                "Autotask rejected the API username, secret, or integration code."), default);
        }

        if (response.Status == System.Net.HttpStatusCode.Forbidden) {
            return (VendorCallResult.Failure(
                "read_forbidden",
                "Autotask denied the read. Check the API-only user security level."), default);
        }

        if (!response.IsSuccess) {
            return (VendorCallResult.Failure(
                "read_failed",
                $"Autotask {entity} query failed with HTTP {(int)response.Status}."), default);
        }

        if (!VendorHttp.LooksLikeJson(response.Body)) {
            return (VendorCallResult.Failure("read_not_json", "Autotask query did not return JSON."), default);
        }

        try {
            using var doc = JsonDocument.Parse(response.Body);
            return (null, doc.RootElement.Clone());
        } catch (JsonException) {
            return (VendorCallResult.Failure("read_not_json", "Autotask query did not return JSON."), default);
        }
    }

    private async Task<(VendorCallResult? Failure, List<SyncedDraft> Records)> PullAsync(
        AutotaskSession session,
        string resource,
        string entity,
        CancellationToken cancellationToken) {
        var records = new List<SyncedDraft>();
        var read = await QueryAsync(session, entity, SyncSupport.MaxRecords, cancellationToken);
        if (read.Failure is not null) {
            return (read.Failure, records);
        }

        foreach (var item in SyncSupport.ReadItems(read.Root, "items")) {
            records.Add(new SyncedDraft(
                resource,
                SyncSupport.ExternalId(item, records.Count),
                SyncSupport.DisplayName(item),
                SyncSupport.SanitizePayload(item)));
            if (records.Count >= SyncSupport.MaxRecords) {
                break;
            }
        }

        return (null, records);
    }

    private sealed record AutotaskSession(
        HttpClient? Http,
        Uri? Zone,
        string? Username,
        string? Secret,
        string? IntegrationCode,
        string? ZoneUrl,
        VendorCallResult? Failure) {
        public static AutotaskSession Ok(
            HttpClient http,
            Uri zone,
            string username,
            string secret,
            string integrationCode) =>
            new(http, zone, username, secret, integrationCode, UrlRules.FormatBaseUrl(zone), null);

        public static AutotaskSession Fail(VendorCallResult failure) =>
            new(null, null, null, null, null, null, failure);
    }
}

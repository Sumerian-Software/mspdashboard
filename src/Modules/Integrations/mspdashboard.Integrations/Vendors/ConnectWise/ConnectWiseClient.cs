using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using mspdashboard.Integrations.Http;
using mspdashboard.Integrations.Sync;

namespace mspdashboard.Integrations.Vendors.ConnectWise;

/// <summary>
/// Unattended ConnectWise PSA access with an API member public/private key pair and clientId header.
/// Authorization: Basic base64(companyId+publicKey:privateKey).
/// </summary>
public sealed class ConnectWiseClient {
    public const string HttpClientName = "connectwise";

    private readonly VendorHttp _http;

    public ConnectWiseClient(VendorHttp http) {
        _http = http;
    }

    public async Task<VendorCallResult> CheckAsync(
        string instanceUrl,
        string companyId,
        string publicKey,
        string privateKey,
        string clientId,
        CancellationToken cancellationToken) {
        var session = Open(instanceUrl, companyId, publicKey, privateKey, clientId);
        if (session.Failure is not null) {
            return session.Failure;
        }

        var read = await GetAsync(session, "/company/companies?pageSize=1&page=1", cancellationToken);
        if (read.Failure is not null) {
            return read.Failure;
        }

        var count = SyncSupport.ReadItems(read.Root).Count;
        return VendorCallResult.Success("ConnectWise PSA", $"ConnectWise company read succeeded ({count} in the first page).");
    }

    public async Task<VendorSyncResult> SyncAsync(
        string instanceUrl,
        string companyId,
        string publicKey,
        string privateKey,
        string clientId,
        CancellationToken cancellationToken) {
        var session = Open(instanceUrl, companyId, publicKey, privateKey, clientId);
        if (session.Failure is not null) {
            return VendorSyncResult.Failure(session.Failure.FailureCode!, session.Failure.Message);
        }

        var records = new List<SyncedDraft>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (resource, path) in new[] {
                     ("tickets", "/service/tickets"),
                     ("companies", "/company/companies"),
                     ("contacts", "/company/contacts"),
                     ("agreements", "/finance/agreements"),
                     ("invoices", "/finance/invoices")
                 }) {
            var pulled = await PullAsync(session, resource, path, cancellationToken);
            if (pulled.Failure is not null) {
                return VendorSyncResult.Failure(pulled.Failure.FailureCode!, pulled.Failure.Message);
            }

            counts[resource] = pulled.Records.Count;
            records.AddRange(pulled.Records);
        }

        return VendorSyncResult.Success("ConnectWise PSA", counts, records);
    }

    internal static bool TryNormalizeInstanceUrl(string instanceUrl, out Uri instance, out string error) {
        if (!UrlRules.TryNormalizeAbsoluteHttpUrl(instanceUrl, "ConnectWise instance URL", out instance, out error)) {
            return false;
        }

        return true;
    }

    internal static string ApiRoot(Uri instance) {
        var baseUrl = UrlRules.FormatBaseUrl(instance);
        if (baseUrl.Contains("/apis/3.0", StringComparison.OrdinalIgnoreCase)) {
            return baseUrl.TrimEnd('/');
        }

        if (baseUrl.Contains("/v4_6_release", StringComparison.OrdinalIgnoreCase)) {
            return baseUrl.TrimEnd('/') + "/apis/3.0";
        }

        return baseUrl.TrimEnd('/') + "/v4_6_release/apis/3.0";
    }

    private ConnectWiseSession Open(
        string instanceUrl,
        string companyId,
        string publicKey,
        string privateKey,
        string clientId) {
        if (!TryNormalizeInstanceUrl(instanceUrl, out var instance, out var error)) {
            return ConnectWiseSession.Fail(VendorCallResult.Failure("invalid_instance_url", error));
        }

        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{companyId}+{publicKey}:{privateKey}"));
        return ConnectWiseSession.Ok(_http.Create(HttpClientName), instance, basic, clientId);
    }

    private async Task<(VendorCallResult? Failure, JsonElement Root)> GetAsync(
        ConnectWiseSession session,
        string path,
        CancellationToken cancellationToken) {
        var url = $"{ApiRoot(session.Instance!)}{path}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", session.Basic);
        request.Headers.TryAddWithoutValidation("clientId", session.ClientId);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var response = await _http.SendAsync(
            session.Http!, request, "ConnectWise PSA", session.Instance!.Host, "read", cancellationToken);
        if (!response.Reached) {
            return (VendorCallResult.Failure(response.FailureCode!, response.Message!), default);
        }

        if (response.Status == System.Net.HttpStatusCode.Unauthorized ||
            response.Body.Contains("Invalid Token", StringComparison.OrdinalIgnoreCase)) {
            return (VendorCallResult.Failure(
                "invalid_credentials",
                "ConnectWise rejected the company id, API keys, or clientId header."), default);
        }

        if (response.Status == System.Net.HttpStatusCode.Forbidden) {
            return (VendorCallResult.Failure(
                "read_forbidden",
                "ConnectWise denied the read. Check the API member security role."), default);
        }

        if (!response.IsSuccess) {
            return (VendorCallResult.Failure(
                "read_failed",
                $"ConnectWise read failed with HTTP {(int)response.Status}."), default);
        }

        if (!VendorHttp.LooksLikeJson(response.Body)) {
            return (VendorCallResult.Failure("read_not_json", "ConnectWise read did not return JSON."), default);
        }

        try {
            using var doc = JsonDocument.Parse(response.Body);
            return (null, doc.RootElement.Clone());
        } catch (JsonException) {
            return (VendorCallResult.Failure("read_not_json", "ConnectWise read did not return JSON."), default);
        }
    }

    private async Task<(VendorCallResult? Failure, List<SyncedDraft> Records)> PullAsync(
        ConnectWiseSession session,
        string resource,
        string path,
        CancellationToken cancellationToken) {
        var records = new List<SyncedDraft>();
        var page = 1;
        while (records.Count < SyncSupport.MaxRecords) {
            var read = await GetAsync(
                session,
                $"{path}?pageSize={SyncSupport.PageSize}&page={page}",
                cancellationToken);
            if (read.Failure is not null) {
                return (read.Failure, records);
            }

            var items = SyncSupport.ReadItems(read.Root);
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

    private sealed record ConnectWiseSession(
        HttpClient? Http,
        Uri? Instance,
        string? Basic,
        string? ClientId,
        VendorCallResult? Failure) {
        public static ConnectWiseSession Ok(HttpClient http, Uri instance, string basic, string clientId) =>
            new(http, instance, basic, clientId, null);

        public static ConnectWiseSession Fail(VendorCallResult failure) =>
            new(null, null, null, null, failure);
    }
}

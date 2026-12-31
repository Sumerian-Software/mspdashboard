using System.Net.Http.Headers;
using System.Text.Json;
using mspdashboard.Integrations.Http;
using mspdashboard.Integrations.Sync;

namespace mspdashboard.Integrations.Vendors.MicrosoftGraph;

/// <summary>
/// App-only Microsoft Graph access after admin consent in the target tenant.
/// Token: POST https://login.microsoftonline.com/{tenant}/oauth2/v2.0/token
/// grant_type=client_credentials scope=https://graph.microsoft.com/.default
/// CSP GDAP cannot use third-party app-only consent; that limit is shown in the UI.
/// </summary>
public sealed class MicrosoftGraphClient {
    public const string HttpClientName = "microsoft-graph";
    private const string TokenHost = "login.microsoftonline.com";
    private const string GraphBase = "https://graph.microsoft.com/v1.0";

    private readonly VendorHttp _http;

    public MicrosoftGraphClient(VendorHttp http) {
        _http = http;
    }

    public async Task<VendorCallResult> CheckAsync(
        string directoryTenantId,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken) {
        var token = await RequestTokenAsync(directoryTenantId, clientId, clientSecret, cancellationToken);
        if (token.Failure is not null) {
            return token.Failure;
        }

        var read = await GetAsync(token.AccessToken!, $"{GraphBase}/users?$top=1&$select=id,displayName", cancellationToken);
        if (read.Failure is not null) {
            return read.Failure;
        }

        var count = SyncSupport.ReadItems(read.Root, "value").Count;
        return VendorCallResult.Success("Microsoft Graph", $"Microsoft Graph user read succeeded ({count} in the first page).");
    }

    public async Task<VendorSyncResult> SyncAsync(
        string directoryTenantId,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken) {
        var token = await RequestTokenAsync(directoryTenantId, clientId, clientSecret, cancellationToken);
        if (token.Failure is not null) {
            return VendorSyncResult.Failure(token.Failure.FailureCode!, token.Failure.Message);
        }

        var records = new List<SyncedDraft>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        var pulls = new (string Resource, string Url)[] {
            ("users", $"{GraphBase}/users?$top={SyncSupport.PageSize}&$select=id,displayName,userPrincipalName,accountEnabled,assignedLicenses"),
            ("groups", $"{GraphBase}/groups?$top={SyncSupport.PageSize}&$select=id,displayName,mailEnabled,securityEnabled"),
            ("devices", $"{GraphBase}/devices?$top={SyncSupport.PageSize}&$select=id,displayName,operatingSystem,accountEnabled"),
            ("licenseAssignments", $"{GraphBase}/subscribedSkus?$select=id,skuId,skuPartNumber,consumedUnits,prepaidUnits")
        };

        foreach (var pull in pulls) {
            var pulled = await PullGraphAsync(token.AccessToken!, pull.Resource, pull.Url, cancellationToken);
            if (pulled.Failure is not null) {
                return VendorSyncResult.Failure(pulled.Failure.FailureCode!, pulled.Failure.Message);
            }

            counts[pull.Resource] = pulled.Records.Count;
            records.AddRange(pulled.Records);
        }

        return VendorSyncResult.Success("Microsoft Graph", counts, records);
    }

    /// <summary>
    /// Reads Entra users and devices, then Intune managed devices when the tenant exposes them.
    /// Intune denial does not fail the Entra read.
    /// </summary>
    public async Task<(VendorSyncResult Sync, bool? IntuneAvailable, string? IntuneMessage)> SyncClientTenantAsync(
        string directoryTenantId,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken) {
        var token = await RequestTokenAsync(directoryTenantId, clientId, clientSecret, cancellationToken);
        if (token.Failure is not null) {
            return (VendorSyncResult.Failure(token.Failure.FailureCode!, token.Failure.Message), null, null);
        }

        var records = new List<SyncedDraft>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var pull in new (string Resource, string Url)[] {
                     ("users", $"{GraphBase}/users?$top={SyncSupport.PageSize}&$select=id,displayName,userPrincipalName,accountEnabled,assignedLicenses"),
                     ("devices", $"{GraphBase}/devices?$top={SyncSupport.PageSize}&$select=id,displayName,operatingSystem,accountEnabled")
                 }) {
            var pulled = await PullGraphAsync(token.AccessToken!, pull.Resource, pull.Url, cancellationToken);
            if (pulled.Failure is not null) {
                return (VendorSyncResult.Failure(pulled.Failure.FailureCode!, pulled.Failure.Message), null, null);
            }

            counts[pull.Resource] = pulled.Records.Count;
            records.AddRange(pulled.Records);
        }

        var intune = await PullGraphAsync(
            token.AccessToken!,
            "intuneDevices",
            $"{GraphBase}/deviceManagement/managedDevices?$top={SyncSupport.PageSize}&$select=id,deviceName,operatingSystem,complianceState,userPrincipalName,serialNumber,wiFiMacAddress,ethernetMacAddress",
            cancellationToken);
        bool? intuneAvailable;
        string? intuneMessage;
        if (intune.Failure is not null) {
            intuneAvailable = false;
            intuneMessage = intune.Failure.FailureCode is "read_forbidden" or "read_failed"
                ? "This tenant did not expose Intune managed devices. Entra users and devices were still read."
                : intune.Failure.Message;
            counts["intuneDevices"] = 0;
        } else {
            intuneAvailable = true;
            intuneMessage = $"Intune managed device read succeeded ({intune.Records.Count} stored).";
            counts["intuneDevices"] = intune.Records.Count;
            records.AddRange(intune.Records);
        }

        var sync = VendorSyncResult.Success("Client Microsoft tenant", counts, records);
        if (intuneAvailable is false && !string.IsNullOrWhiteSpace(intuneMessage)) {
            sync = sync with { Message = $"{sync.Message} {intuneMessage}" };
        }

        return (sync, intuneAvailable, intuneMessage);
    }

    private async Task<(string? AccessToken, VendorCallResult? Failure)> RequestTokenAsync(
        string directoryTenantId,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken) {
        if (string.IsNullOrWhiteSpace(directoryTenantId)) {
            return (null, VendorCallResult.Failure("invalid_tenant", "Microsoft Entra tenant id is required."));
        }

        var tenant = directoryTenantId.Trim();
        var tokenUrl = $"https://{TokenHost}/{Uri.EscapeDataString(tenant)}/oauth2/v2.0/token";
        var http = _http.Create(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, tokenUrl) {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["scope"] = "https://graph.microsoft.com/.default"
            })
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var response = await _http.SendAsync(http, request, "Microsoft Graph", TokenHost, "token", cancellationToken);
        if (!response.Reached) {
            return (null, VendorCallResult.Failure(response.FailureCode!, response.Message!));
        }

        if (!response.IsSuccess) {
            return (null, MapTokenFailure(response.Body, response.Status));
        }

        var accessToken = VendorHttp.TryReadAccessToken(response.Body);
        if (accessToken is null) {
            return (null, VendorCallResult.Failure(
                "token_missing",
                "Microsoft identity platform token response did not include an access token."));
        }

        return (accessToken, null);
    }

    private async Task<(VendorCallResult? Failure, JsonElement Root)> GetAsync(
        string accessToken,
        string url,
        CancellationToken cancellationToken) {
        var http = _http.Create(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var response = await _http.SendAsync(http, request, "Microsoft Graph", "graph.microsoft.com", "read", cancellationToken);
        if (!response.Reached) {
            return (VendorCallResult.Failure(response.FailureCode!, response.Message!), default);
        }

        if (response.Status == System.Net.HttpStatusCode.Unauthorized) {
            return (VendorCallResult.Failure("read_unauthorized", "Microsoft Graph rejected the access token."), default);
        }

        if (response.Status == System.Net.HttpStatusCode.Forbidden) {
            return (VendorCallResult.Failure(
                "read_forbidden",
                "Microsoft Graph denied the read. Grant application permissions and admin consent in this tenant."), default);
        }

        if (!response.IsSuccess) {
            return (VendorCallResult.Failure(
                "read_failed",
                $"Microsoft Graph read failed with HTTP {(int)response.Status}."), default);
        }

        if (!VendorHttp.LooksLikeJson(response.Body)) {
            return (VendorCallResult.Failure("read_not_json", "Microsoft Graph read did not return JSON."), default);
        }

        try {
            using var doc = JsonDocument.Parse(response.Body);
            return (null, doc.RootElement.Clone());
        } catch (JsonException) {
            return (VendorCallResult.Failure("read_not_json", "Microsoft Graph read did not return JSON."), default);
        }
    }

    private async Task<(VendorCallResult? Failure, List<SyncedDraft> Records)> PullGraphAsync(
        string accessToken,
        string resource,
        string url,
        CancellationToken cancellationToken) {
        var records = new List<SyncedDraft>();
        string? next = url;
        while (!string.IsNullOrWhiteSpace(next) && records.Count < SyncSupport.MaxRecords) {
            var read = await GetAsync(accessToken, next, cancellationToken);
            if (read.Failure is not null) {
                return (read.Failure, records);
            }

            foreach (var item in SyncSupport.ReadItems(read.Root, "value")) {
                var id = resource == "licenseAssignments" && item.TryGetProperty("skuId", out var sku)
                    ? sku.ToString()
                    : SyncSupport.ExternalId(item, records.Count);
                var name = resource == "licenseAssignments" &&
                           item.TryGetProperty("skuPartNumber", out var part) &&
                           part.ValueKind == JsonValueKind.String
                    ? part.GetString() ?? id
                    : SyncSupport.DisplayName(item);
                records.Add(new SyncedDraft(resource, id, name, SyncSupport.SanitizePayload(item)));
                if (records.Count >= SyncSupport.MaxRecords) {
                    break;
                }
            }

            next = null;
            if (read.Root.ValueKind == JsonValueKind.Object &&
                read.Root.TryGetProperty("@odata.nextLink", out var link) &&
                link.ValueKind == JsonValueKind.String) {
                next = link.GetString();
            }
        }

        return (null, records);
    }

    private static VendorCallResult MapTokenFailure(string body, System.Net.HttpStatusCode status) {
        var error = VendorHttp.TryReadOAuthError(body);
        var description = VendorHttp.TryReadOAuthErrorDescription(body) ?? string.Empty;

        if (description.Contains("AADSTS7000215", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(error, "invalid_client", StringComparison.OrdinalIgnoreCase)) {
            return VendorCallResult.Failure(
                "invalid_client",
                "Microsoft identity platform rejected the client id or client secret (invalid_client).");
        }

        if (description.Contains("AADSTS700016", StringComparison.OrdinalIgnoreCase) ||
            description.Contains("AADSTS90002", StringComparison.OrdinalIgnoreCase)) {
            return VendorCallResult.Failure(
                "invalid_tenant_or_app",
                "Microsoft identity platform could not find the tenant or application.");
        }

        if (description.Contains("AADSTS65001", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(error, "unauthorized_client", StringComparison.OrdinalIgnoreCase)) {
            return VendorCallResult.Failure(
                "consent_required",
                "Microsoft Graph needs admin consent for this app in the target tenant.");
        }

        if (!string.IsNullOrWhiteSpace(error)) {
            return VendorCallResult.Failure(error, $"Microsoft identity platform token request failed: {error}.");
        }

        return VendorCallResult.Failure(
            "token_failed",
            $"Microsoft identity platform token request failed with HTTP {(int)status}.");
    }
}

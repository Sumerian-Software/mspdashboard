using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using mspdashboard.Integrations.Http;
using mspdashboard.Integrations.Sync;

namespace mspdashboard.Integrations.Vendors.QuickBooks;

/// <summary>
/// QuickBooks Online uses authorization-code consent, then refresh tokens.
/// Client credentials cannot read a QuickBooks company.
/// </summary>
public sealed class QuickBooksClient {
    public const string HttpClientName = "quickbooks";
    public const string AuthorizeUrl = "https://appcenter.intuit.com/connect/oauth2";
    public const string TokenUrl = "https://oauth.platform.intuit.com/oauth2/v1/tokens/bearer";
    public const string AccountingScope = "com.intuit.quickbooks.accounting";

    private readonly VendorHttp _http;

    public QuickBooksClient(VendorHttp http) {
        _http = http;
    }

    public string BuildAuthorizeUrl(string clientId, string redirectUri, string state) {
        var query = new Dictionary<string, string> {
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = AccountingScope,
            ["state"] = state
        };
        return AuthorizeUrl + "?" + string.Join("&", query.Select(kvp =>
            $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));
    }

    public Task<QuickBooksTokenResult> ExchangeCodeAsync(
        string clientId,
        string clientSecret,
        string code,
        string redirectUri,
        CancellationToken cancellationToken) {
        return RequestTokenAsync(
            clientId,
            clientSecret,
            new Dictionary<string, string> {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = redirectUri
            },
            cancellationToken);
    }

    public Task<QuickBooksTokenResult> RefreshAsync(
        string clientId,
        string clientSecret,
        string refreshToken,
        CancellationToken cancellationToken) {
        return RequestTokenAsync(
            clientId,
            clientSecret,
            new Dictionary<string, string> {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = refreshToken
            },
            cancellationToken);
    }

    public async Task<VendorCallResult> CheckAsync(
        string environment,
        string realmId,
        string accessToken,
        CancellationToken cancellationToken) {
        var read = await GetAsync(
            environment,
            realmId,
            accessToken,
            $"/v3/company/{Uri.EscapeDataString(realmId)}/companyinfo/{Uri.EscapeDataString(realmId)}",
            cancellationToken);
        if (read.Failure is not null) {
            return read.Failure;
        }

        var name = "QuickBooks company";
        if (read.Root.ValueKind == JsonValueKind.Object &&
            read.Root.TryGetProperty("CompanyInfo", out var info) &&
            info.TryGetProperty("CompanyName", out var companyName) &&
            companyName.ValueKind == JsonValueKind.String) {
            name = companyName.GetString() ?? name;
        }

        return VendorCallResult.Success("QuickBooks Online", $"QuickBooks company read succeeded for {name}.");
    }

    public async Task<VendorSyncResult> SyncAsync(
        string environment,
        string realmId,
        string accessToken,
        CancellationToken cancellationToken) {
        var records = new List<SyncedDraft>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (resource, entity) in new[] {
                     ("customers", "Customer"),
                     ("invoices", "Invoice"),
                     ("payments", "Payment"),
                     ("items", "Item"),
                     ("accounts", "Account")
                 }) {
            var pulled = await QueryAsync(environment, realmId, accessToken, resource, entity, cancellationToken);
            if (pulled.Failure is not null) {
                return VendorSyncResult.Failure(pulled.Failure.FailureCode!, pulled.Failure.Message);
            }

            counts[resource] = pulled.Records.Count;
            records.AddRange(pulled.Records);
        }

        return VendorSyncResult.Success("QuickBooks Online", counts, records);
    }

    public static string ApiBase(string environment) {
        return string.Equals(environment, "sandbox", StringComparison.OrdinalIgnoreCase)
            ? "https://sandbox-quickbooks.api.intuit.com"
            : "https://quickbooks.api.intuit.com";
    }

    private async Task<QuickBooksTokenResult> RequestTokenAsync(
        string clientId,
        string clientSecret,
        Dictionary<string, string> form,
        CancellationToken cancellationToken) {
        var http = _http.Create(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, TokenUrl) {
            Content = new FormUrlEncodedContent(form)
        };
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var response = await _http.SendAsync(
            http, request, "QuickBooks Online", "oauth.platform.intuit.com", "token", cancellationToken);
        if (!response.Reached) {
            return QuickBooksTokenResult.Fail(response.FailureCode!, response.Message!);
        }

        if (!response.IsSuccess) {
            var error = VendorHttp.TryReadOAuthError(response.Body);
            if (string.Equals(error, "invalid_client", StringComparison.OrdinalIgnoreCase)) {
                return QuickBooksTokenResult.Fail(
                    "invalid_client",
                    "Intuit rejected the QuickBooks client id or client secret (invalid_client).");
            }

            if (string.Equals(error, "invalid_grant", StringComparison.OrdinalIgnoreCase)) {
                return QuickBooksTokenResult.Fail(
                    "invalid_grant",
                    "Intuit rejected the QuickBooks authorization code or refresh token (invalid_grant).");
            }

            if (!string.IsNullOrWhiteSpace(error)) {
                return QuickBooksTokenResult.Fail(error, $"Intuit token request failed: {error}.");
            }

            return QuickBooksTokenResult.Fail(
                "token_failed",
                $"Intuit token request failed with HTTP {(int)response.Status}.");
        }

        var access = VendorHttp.TryReadAccessToken(response.Body);
        var refresh = VendorHttp.TryReadRefreshToken(response.Body);
        if (access is null) {
            return QuickBooksTokenResult.Fail(
                "token_missing",
                "Intuit token response did not include an access token.");
        }

        return QuickBooksTokenResult.Ok(access, refresh, VendorHttp.TryReadExpiresIn(response.Body) ?? 3600);
    }

    private async Task<(VendorCallResult? Failure, JsonElement Root)> GetAsync(
        string environment,
        string realmId,
        string accessToken,
        string path,
        CancellationToken cancellationToken) {
        var http = _http.Create(HttpClientName);
        var url = ApiBase(environment) + path;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var host = new Uri(ApiBase(environment)).Host;
        var response = await _http.SendAsync(http, request, "QuickBooks Online", host, "read", cancellationToken);
        if (!response.Reached) {
            return (VendorCallResult.Failure(response.FailureCode!, response.Message!), default);
        }

        if (response.Status == System.Net.HttpStatusCode.Unauthorized) {
            return (VendorCallResult.Failure("read_unauthorized", "QuickBooks rejected the access token."), default);
        }

        if (response.Status == System.Net.HttpStatusCode.Forbidden) {
            return (VendorCallResult.Failure("read_forbidden", "QuickBooks denied the read."), default);
        }

        if (!response.IsSuccess) {
            return (VendorCallResult.Failure(
                "read_failed",
                $"QuickBooks read failed with HTTP {(int)response.Status}."), default);
        }

        if (!VendorHttp.LooksLikeJson(response.Body)) {
            return (VendorCallResult.Failure("read_not_json", "QuickBooks read did not return JSON."), default);
        }

        try {
            using var doc = JsonDocument.Parse(response.Body);
            return (null, doc.RootElement.Clone());
        } catch (JsonException) {
            return (VendorCallResult.Failure("read_not_json", "QuickBooks read did not return JSON."), default);
        }
    }

    private async Task<(VendorCallResult? Failure, List<SyncedDraft> Records)> QueryAsync(
        string environment,
        string realmId,
        string accessToken,
        string resource,
        string entity,
        CancellationToken cancellationToken) {
        var records = new List<SyncedDraft>();
        var start = 1;
        while (records.Count < SyncSupport.MaxRecords) {
            var query = Uri.EscapeDataString(
                $"SELECT * FROM {entity} STARTPOSITION {start} MAXRESULTS {SyncSupport.PageSize}");
            var read = await GetAsync(
                environment,
                realmId,
                accessToken,
                $"/v3/company/{Uri.EscapeDataString(realmId)}/query?query={query}",
                cancellationToken);
            if (read.Failure is not null) {
                return (read.Failure, records);
            }

            var items = SyncSupport.ReadItems(read.Root, entity);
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

            start += items.Count;
        }

        return (null, records);
    }
}

public sealed record QuickBooksTokenResult(
    bool Succeeded,
    string? AccessToken,
    string? RefreshToken,
    int ExpiresIn,
    string? FailureCode,
    string? Message) {
    public static QuickBooksTokenResult Ok(string accessToken, string? refreshToken, int expiresIn) =>
        new(true, accessToken, refreshToken, expiresIn, null, null);

    public static QuickBooksTokenResult Fail(string failureCode, string message) =>
        new(false, null, null, 0, failureCode, message);
}

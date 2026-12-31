using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using mspdashboard.Integrations.Http;
using mspdashboard.Integrations.Sync;

namespace mspdashboard.Integrations.Vendors.ItGlue;

/// <summary>
/// Unattended IT Glue access with an API key in x-api-key.
/// First sync reads organizations, configurations, contacts, and document metadata.
/// Document bodies, document sections, and password resources are not requested.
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

        var documents = await PullDocumentMetadataAsync(session, cancellationToken);
        if (documents.Failure is not null) {
            return VendorSyncResult.Failure(documents.Failure.FailureCode!, documents.Failure.Message);
        }

        counts["documents"] = documents.Records.Count;
        records.AddRange(documents.Records);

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

    /// <summary>
    /// Document metadata is listed per organization. The list payload can include
    /// serialized document content; that field is dropped before the snapshot is stored.
    /// GET /documents/:id and section endpoints return complete document bodies and are not called.
    /// </summary>
    private async Task<(VendorCallResult? Failure, List<SyncedDraft> Records)> PullDocumentMetadataAsync(
        ItGlueSession session,
        CancellationToken cancellationToken) {
        var organizations = await ListOrganizationIdsAsync(session, cancellationToken);
        if (organizations.Failure is not null) {
            return (organizations.Failure, []);
        }

        var records = new List<SyncedDraft>();
        foreach (var organizationId in organizations.Ids) {
            if (records.Count >= SyncSupport.MaxRecords) {
                break;
            }

            var pulled = await PullDocumentsForOrganizationAsync(
                session, organizationId, SyncSupport.MaxRecords - records.Count, cancellationToken);
            if (pulled.Failure is not null) {
                return (pulled.Failure, records);
            }

            records.AddRange(pulled.Records);
        }

        return (null, records);
    }

    private async Task<(VendorCallResult? Failure, List<string> Ids)> ListOrganizationIdsAsync(
        ItGlueSession session,
        CancellationToken cancellationToken) {
        var ids = new List<string>();
        var page = 1;
        while (true) {
            var read = await GetAsync(
                session,
                $"/organizations?page[size]={SyncSupport.PageSize}&page[number]={page}",
                cancellationToken);
            if (read.Failure is not null) {
                return (read.Failure, ids);
            }

            var items = SyncSupport.ReadItems(read.Root, "data");
            if (items.Count == 0) {
                break;
            }

            foreach (var item in items) {
                var id = SyncSupport.ExternalId(item, ids.Count);
                if (!id.StartsWith("row-", StringComparison.Ordinal)) {
                    ids.Add(id);
                }
            }

            if (items.Count < SyncSupport.PageSize) {
                break;
            }

            page++;
        }

        return (null, ids);
    }

    private async Task<(VendorCallResult? Failure, List<SyncedDraft> Records)> PullDocumentsForOrganizationAsync(
        ItGlueSession session,
        string organizationId,
        int remaining,
        CancellationToken cancellationToken) {
        var records = new List<SyncedDraft>();
        var page = 1;
        var encodedId = Uri.EscapeDataString(organizationId);
        while (records.Count < remaining) {
            var read = await GetAsync(
                session,
                $"/organizations/{encodedId}/relationships/documents?filter[document_folder_id]=null&page[size]={SyncSupport.PageSize}&page[number]={page}",
                cancellationToken);
            if (read.Failure is not null) {
                if (read.Failure.FailureCode == "read_failed" &&
                    read.Failure.Message.Contains("HTTP 404", StringComparison.Ordinal)) {
                    return (VendorCallResult.Failure(
                        "documents_unavailable",
                        "IT Glue document metadata could not be read for an organization."), records);
                }

                return (read.Failure, records);
            }

            var items = SyncSupport.ReadItems(read.Root, "data");
            if (items.Count == 0) {
                break;
            }

            foreach (var item in items) {
                records.Add(new SyncedDraft(
                    "documents",
                    SyncSupport.ExternalId(item, records.Count),
                    SyncSupport.DisplayName(item),
                    DocumentMetadataPayload(item)));
                if (records.Count >= remaining) {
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

    private static string DocumentMetadataPayload(JsonElement item) {
        try {
            var node = JsonNode.Parse(SyncSupport.SanitizePayload(item));
            if (node is JsonObject root) {
                root.Remove("content");
                if (root["attributes"] is JsonObject attributes) {
                    attributes.Remove("content");
                }
            }

            var json = node?.ToJsonString() ?? "{}";
            return json.Length <= SyncSupport.MaxPayloadChars ? json : json[..SyncSupport.MaxPayloadChars];
        } catch (JsonException) {
            return "{}";
        }
    }

    private sealed record ItGlueSession(HttpClient? Http, Uri? Base, string? ApiKey, VendorCallResult? Failure) {
        public static ItGlueSession Ok(HttpClient http, Uri uri, string apiKey) => new(http, uri, apiKey, null);
        public static ItGlueSession Fail(VendorCallResult failure) => new(null, null, null, failure);
    }
}

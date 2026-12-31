using System.Text.Json;

namespace mspdashboard.Integrations.Services;

/// <summary>
/// Public CISA Known Exploited Vulnerabilities catalog.
/// Caches the feed briefly. Does not keep advisory body text that could include exploit detail.
/// </summary>
public sealed class CisaKevCatalog {
    public const string HttpClientName = "cisa-kev";
    public const string FeedUrl = "https://www.cisa.gov/sites/default/files/feeds/known_exploited_vulnerabilities.json";
    public const string CatalogUrl = "https://www.cisa.gov/known-exploited-vulnerabilities-catalog";
    public const string SourceName = "CISA Known Exploited Vulnerabilities";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly object _gate = new();
    private IReadOnlyList<KevEntry>? _entries;
    private DateTime _cachedAt;

    public CisaKevCatalog(IHttpClientFactory httpClientFactory) {
        _httpClientFactory = httpClientFactory;
    }

    public async Task<(IReadOnlyList<KevEntry>? Entries, string? Failure)> GetAsync(CancellationToken cancellationToken) {
        lock (_gate) {
            if (_entries is not null && DateTime.UtcNow - _cachedAt < TimeSpan.FromMinutes(15)) {
                return (_entries, null);
            }
        }

        try {
            var http = _httpClientFactory.CreateClient(HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, FeedUrl);
            request.Headers.Accept.ParseAdd("application/json");
            request.Headers.UserAgent.ParseAdd("mspdashboard-threats/1.0");
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) {
                return (null, $"CISA known exploited vulnerabilities feed returned HTTP {(int)response.StatusCode}.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (!doc.RootElement.TryGetProperty("vulnerabilities", out var list) ||
                list.ValueKind != JsonValueKind.Array) {
                return (null, "CISA known exploited vulnerabilities feed did not include a vulnerability list.");
            }

            var entries = new List<KevEntry>();
            foreach (var item in list.EnumerateArray()) {
                var cve = Read(item, "cveID");
                var vendor = Read(item, "vendorProject");
                var product = Read(item, "product");
                var title = Read(item, "vulnerabilityName");
                if (string.IsNullOrWhiteSpace(cve) || string.IsNullOrWhiteSpace(title)) {
                    continue;
                }

                entries.Add(new KevEntry(
                    cve,
                    vendor ?? string.Empty,
                    product ?? string.Empty,
                    title,
                    Read(item, "dateAdded")));
            }

            lock (_gate) {
                _entries = entries;
                _cachedAt = DateTime.UtcNow;
            }

            return (entries, null);
        } catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) {
            return (null, "CISA known exploited vulnerabilities feed timed out.");
        } catch (HttpRequestException) {
            return (null, "CISA known exploited vulnerabilities feed could not be reached.");
        } catch (JsonException) {
            return (null, "CISA known exploited vulnerabilities feed did not return JSON.");
        }
    }

    private static string? Read(JsonElement item, string name) {
        if (item.ValueKind == JsonValueKind.Object &&
            item.TryGetProperty(name, out var property) &&
            property.ValueKind == JsonValueKind.String) {
            return property.GetString();
        }

        return null;
    }
}

public sealed record KevEntry(
    string CveId,
    string VendorProject,
    string Product,
    string Title,
    string? DateAdded);

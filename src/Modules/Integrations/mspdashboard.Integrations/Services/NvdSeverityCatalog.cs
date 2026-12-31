using System.Text.Json;

namespace mspdashboard.Integrations.Services;

/// <summary>
/// Reads published CVSS severity from the public NVD CVE API.
/// Does not keep descriptions, references, or other advisory text.
/// </summary>
public sealed class NvdSeverityCatalog {
    public const string HttpClientName = "nvd-cve";
    public const string SourceName = "NVD";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly object _gate = new();
    private readonly Dictionary<string, string> _cache = new(StringComparer.OrdinalIgnoreCase);

    public NvdSeverityCatalog(IHttpClientFactory httpClientFactory) {
        _httpClientFactory = httpClientFactory;
    }

    public async Task<IReadOnlyDictionary<string, string>> GetAsync(
        IReadOnlyList<string> cveIds,
        CancellationToken cancellationToken) {
        var missing = new List<string>();
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        lock (_gate) {
            foreach (var id in cveIds.Distinct(StringComparer.OrdinalIgnoreCase)) {
                if (_cache.TryGetValue(id, out var severity)) {
                    found[id] = severity;
                } else {
                    missing.Add(id);
                }
            }
        }

        foreach (var batch in missing.Chunk(100)) {
            var loaded = await LoadBatchAsync(batch, cancellationToken);
            lock (_gate) {
                foreach (var pair in loaded) {
                    _cache[pair.Key] = pair.Value;
                    found[pair.Key] = pair.Value;
                }
            }
        }

        return found;
    }

    private async Task<Dictionary<string, string>> LoadBatchAsync(
        IReadOnlyList<string> cveIds,
        CancellationToken cancellationToken) {
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (cveIds.Count == 0) {
            return found;
        }

        try {
            var http = _httpClientFactory.CreateClient(HttpClientName);
            var url = "https://services.nvd.nist.gov/rest/json/cves/2.0?cveIds=" +
                      string.Join(",", cveIds.Select(Uri.EscapeDataString));
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("application/json");
            request.Headers.UserAgent.ParseAdd("mspdashboard-threats/1.0");
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) {
                return found;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (!doc.RootElement.TryGetProperty("vulnerabilities", out var list) ||
                list.ValueKind != JsonValueKind.Array) {
                return found;
            }

            foreach (var item in list.EnumerateArray()) {
                if (!item.TryGetProperty("cve", out var cve)) {
                    continue;
                }

                var id = ReadString(cve, "id");
                var severity = ReadSeverity(cve);
                if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(severity)) {
                    found[id] = severity!;
                }
            }
        } catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) {
            return found;
        } catch (HttpRequestException) {
            return found;
        } catch (JsonException) {
            return found;
        }

        return found;
    }

    private static string? ReadSeverity(JsonElement cve) {
        if (!cve.TryGetProperty("metrics", out var metrics) || metrics.ValueKind != JsonValueKind.Object) {
            return null;
        }

        foreach (var key in new[] { "cvssMetricV40", "cvssMetricV31", "cvssMetricV30", "cvssMetricV2" }) {
            if (!metrics.TryGetProperty(key, out var entries) ||
                entries.ValueKind != JsonValueKind.Array ||
                entries.GetArrayLength() == 0) {
                continue;
            }

            var first = entries[0];
            if (first.TryGetProperty("cvssData", out var data) && data.ValueKind == JsonValueKind.Object) {
                var severity = ReadString(data, "baseSeverity");
                if (!string.IsNullOrWhiteSpace(severity)) {
                    return severity;
                }
            }

            var fallback = ReadString(first, "baseSeverity");
            if (!string.IsNullOrWhiteSpace(fallback)) {
                return fallback;
            }
        }

        return null;
    }

    private static string? ReadString(JsonElement element, string name) {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(name, out var property) &&
            property.ValueKind == JsonValueKind.String) {
            return property.GetString();
        }

        return null;
    }
}

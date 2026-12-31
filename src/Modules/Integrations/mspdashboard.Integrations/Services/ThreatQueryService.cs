using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Entities;

namespace mspdashboard.Integrations.Services;

public sealed class ThreatQueryService : IThreatQuery {
    private readonly IntegrationsDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IntegrationsTenantResolver _tenantResolver;
    private readonly IntegrationsCatalogService _catalog;
    private readonly CisaKevCatalog _kev;
    private readonly NvdSeverityCatalog _nvd;

    public ThreatQueryService(
        IntegrationsDbContext db,
        ITenantContext tenantContext,
        IntegrationsTenantResolver tenantResolver,
        IntegrationsCatalogService catalog,
        CisaKevCatalog kev,
        NvdSeverityCatalog nvd) {
        _db = db;
        _tenantContext = tenantContext;
        _tenantResolver = tenantResolver;
        _catalog = catalog;
        _kev = kev;
        _nvd = nvd;
    }

    public bool HasTenantContext => _tenantResolver.EnsureResolved() && _tenantContext.TenantId.HasValue;

    public async Task<EstateThreatListDto> GetThreatsAsync(Guid? clientId, CancellationToken cancellationToken) {
        var stack = await LoadStackAsync(clientId, cancellationToken);
        if (!stack.HasStackData) {
            return new EstateThreatListDto(
                false, true, null, CisaKevCatalog.SourceName, CisaKevCatalog.CatalogUrl, 0, []);
        }

        var (entries, failure) = await _kev.GetAsync(cancellationToken);
        if (entries is null) {
            return new EstateThreatListDto(
                true,
                false,
                failure ?? "CISA known exploited vulnerabilities feed could not be reached.",
                CisaKevCatalog.SourceName,
                CisaKevCatalog.CatalogUrl,
                0,
                []);
        }

        var matches = new List<(KevEntry Entry, EstateThreatDto Threat)>();
        foreach (var entry in entries) {
            var threat = Match(entry, stack);
            if (threat is not null) {
                matches.Add((entry, threat));
            }
        }

        var newest = matches
            .OrderByDescending(m => m.Entry.DateAdded)
            .ThenBy(m => m.Threat.Title, StringComparer.OrdinalIgnoreCase)
            .Take(100)
            .ToList();

        var severities = await _nvd.GetAsync(newest.Select(m => m.Entry.CveId).ToList(), cancellationToken);
        var threats = newest
            .Select(m => m.Threat with {
                Severity = severities.TryGetValue(m.Entry.CveId, out var severity) ? severity : null
            })
            .ToList();

        return new EstateThreatListDto(
            true,
            true,
            null,
            CisaKevCatalog.SourceName,
            CisaKevCatalog.CatalogUrl,
            matches.Count,
            threats);
    }

    private async Task<EstateStack> LoadStackAsync(Guid? clientId, CancellationToken cancellationToken) {
        var tenantId = _tenantContext.TenantId!.Value;
        var catalog = await _catalog.GetAsync(cancellationToken);
        var configuredTools = catalog.Integrations
            .Where(t => t.Configured && t.ConnectorAvailable)
            .Select(t => t.Provider)
            .ToList();

        var graphQuery = _db.ClientGraphConnections.AsNoTracking().Where(c => c.TenantId == tenantId);
        if (clientId is not null) {
            graphQuery = graphQuery.Where(c => c.EstateClientId == clientId);
        }

        var graphs = await graphQuery.ToListAsync(cancellationToken);
        var records = await LoadScopedRecordsAsync(clientId, cancellationToken);
        var devices = records.Where(r => EstateClassification.DeviceTypes.Contains(r.ResourceType)).ToList();

        if (clientId is not null) {
            var clientProviders = records.Select(r => r.Provider).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var graph in graphs) {
                clientProviders.Add(EstateClassification.ClientGraphProvider(graph.Id));
            }

            configuredTools = configuredTools.Where(clientProviders.Contains).ToList();
        }

        var products = new List<StackProduct>();
        foreach (var provider in configuredTools) {
            products.AddRange(VendorProducts(provider, EstateClassification.DisplayName(provider), null, null));
        }

        var clientNames = await LoadClientNamesAsync(cancellationToken);
        foreach (var graph in graphs) {
            clientNames.TryGetValue(EstateClassification.ClientGraphProvider(graph.Id), out var graphClient);
            products.AddRange(VendorProducts(
                EstateClassification.ClientGraphProvider(graph.Id),
                "Client Microsoft tenant",
                null,
                graphClient));
        }

        foreach (var device in devices) {
            var tool = EstateClassification.DisplayName(device.Provider);
            var clientName = ClientFor(device, clientNames);
            products.Add(new StackProduct(tool, device.DisplayName, null, clientName));
            foreach (var token in ReadProductTokens(device)) {
                products.Add(new StackProduct(tool, device.DisplayName, token, clientName));
                products.AddRange(OsProducts(token, device.DisplayName, clientName, tool));
            }
        }

        var hasStack = configuredTools.Count > 0 || graphs.Count > 0 || devices.Count > 0;
        return new EstateStack(hasStack, products);
    }

    private static EstateThreatDto? Match(KevEntry entry, EstateStack stack) {
        var tools = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var clients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var devices = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var product in stack.Products) {
            if (!Matches(entry, product)) {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(product.Tool)) {
                tools.Add(product.Tool);
            }

            if (!string.IsNullOrWhiteSpace(product.Client)) {
                clients.Add(product.Client!);
            }

            if (!string.IsNullOrWhiteSpace(product.Device)) {
                devices.Add(product.Device!);
            }
        }

        if (tools.Count == 0 && devices.Count == 0) {
            return null;
        }

        var affected = string.IsNullOrWhiteSpace(entry.VendorProject)
            ? entry.Product
            : string.IsNullOrWhiteSpace(entry.Product)
                ? entry.VendorProject
                : $"{entry.VendorProject} {entry.Product}";

        return new EstateThreatDto(
            entry.Title,
            affected,
            null,
            CisaKevCatalog.SourceName,
            $"https://nvd.nist.gov/vuln/detail/{Uri.EscapeDataString(entry.CveId)}",
            tools.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList(),
            clients.OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList(),
            devices.OrderBy(d => d, StringComparer.OrdinalIgnoreCase).ToList());
    }

    private static bool Matches(KevEntry entry, StackProduct product) {
        foreach (var token in product.MatchTokens) {
            if (ContainsName(entry.VendorProject, token) || ContainsName(entry.Product, token)) {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsName(string haystack, string needle) {
        if (string.IsNullOrWhiteSpace(haystack) || string.IsNullOrWhiteSpace(needle) || needle.Length < 3) {
            return false;
        }

        var index = haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
        while (index >= 0) {
            var beforeOk = index == 0 || !char.IsLetterOrDigit(haystack[index - 1]);
            var after = index + needle.Length;
            var afterOk = after >= haystack.Length || !char.IsLetterOrDigit(haystack[after]);
            if (beforeOk && afterOk) {
                return true;
            }

            index = haystack.IndexOf(needle, index + 1, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static IEnumerable<StackProduct> VendorProducts(
        string provider,
        string tool,
        string? device,
        string? client) {
        foreach (var token in Aliases(provider)) {
            yield return new StackProduct(tool, device, token, client);
        }
    }

    private static IEnumerable<StackProduct> OsProducts(string os, string device, string? client, string tool) {
        if (os.Contains("Windows", StringComparison.OrdinalIgnoreCase)) {
            yield return new StackProduct(tool, device, "Windows", client);
        }

        if (os.Contains("macOS", StringComparison.OrdinalIgnoreCase) ||
            os.Contains("Mac OS", StringComparison.OrdinalIgnoreCase) ||
            os.Contains("OS X", StringComparison.OrdinalIgnoreCase)) {
            yield return new StackProduct(tool, device, "Apple", client);
            yield return new StackProduct(tool, device, "macOS", client);
        }
    }

    private static IEnumerable<string> Aliases(string provider) {
        if (provider.StartsWith(EstateClassification.ClientGraphProviderPrefix, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(provider, "microsoft-graph", StringComparison.OrdinalIgnoreCase)) {
            return ["Microsoft", "Windows", "Intune", "Exchange", "SharePoint", "Office"];
        }

        return provider.ToLowerInvariant() switch {
            "halopsa" => ["HaloPSA"],
            "ninjaone" => ["NinjaOne"],
            "huntress" => ["Huntress"],
            "connectwise" => ["ConnectWise"],
            "autotask" => ["Autotask"],
            "itglue" => ["IT Glue"],
            "quickbooks" => ["QuickBooks", "Intuit"],
            _ => [EstateClassification.DisplayName(provider)]
        };
    }

    private static IEnumerable<string> ReadProductTokens(SyncedRecord record) {
        if (string.IsNullOrWhiteSpace(record.PayloadJson)) {
            yield break;
        }

        JsonDocument doc;
        try {
            doc = JsonDocument.Parse(record.PayloadJson);
        } catch (JsonException) {
            yield break;
        }

        using (doc) {
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("attributes", out var attributes) &&
                attributes.ValueKind == JsonValueKind.Object) {
                root = attributes;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in new[] {
                         "operatingSystem", "operating_system", "os", "osName", "platform",
                         "manufacturer", "vendor", "product", "model"
                     }) {
                var value = ReadString(root, name);
                if (!string.IsNullOrWhiteSpace(value) && seen.Add(value)) {
                    yield return value;
                }
            }
        }
    }

    private static string? ReadString(JsonElement root, string name) {
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty(name, out var property) &&
            property.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(property.GetString())) {
            return property.GetString();
        }

        return null;
    }

    private async Task<List<SyncedRecord>> LoadScopedRecordsAsync(Guid? clientId, CancellationToken cancellationToken) {
        var tenantId = _tenantContext.TenantId!.Value;
        var records = await _db.SyncedRecords
            .AsNoTracking()
            .Where(r => r.TenantId == tenantId)
            .ToListAsync(cancellationToken);
        if (clientId is null) {
            return records;
        }

        var clientExists = await _db.EstateClients
            .AsNoTracking()
            .AnyAsync(c => c.TenantId == tenantId && c.Id == clientId, cancellationToken);
        if (!clientExists) {
            return [];
        }

        var sources = await _db.EstateClientSources
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.ClientId == clientId)
            .ToListAsync(cancellationToken);
        var keys = sources
            .Select(s => $"{s.Provider}:{s.ExternalId}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var graphKeys = (await _db.ClientGraphConnections
                .AsNoTracking()
                .Where(c => c.TenantId == tenantId && c.EstateClientId == clientId)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken))
            .Select(EstateClassification.ClientGraphProvider)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return records.Where(record => {
            if (graphKeys.Contains(record.Provider)) {
                return true;
            }

            var clientExternalId = EstateClientLink.AssociatedClientExternalId(record);
            return clientExternalId is not null && keys.Contains($"{record.Provider}:{clientExternalId}");
        }).ToList();
    }

    private async Task<Dictionary<string, string>> LoadClientNamesAsync(CancellationToken cancellationToken) {
        var tenantId = _tenantContext.TenantId!.Value;
        var sources = await _db.EstateClientSources.AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .ToListAsync(cancellationToken);
        var clients = await _db.EstateClients.AsNoTracking()
            .Where(c => c.TenantId == tenantId)
            .ToDictionaryAsync(c => c.Id, cancellationToken);
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources) {
            if (clients.TryGetValue(source.ClientId, out var client)) {
                names[$"{source.Provider}:{source.ExternalId}"] = client.DisplayName;
            }
        }

        var graphs = await _db.ClientGraphConnections.AsNoTracking()
            .Where(c => c.TenantId == tenantId)
            .ToListAsync(cancellationToken);
        foreach (var graph in graphs) {
            if (clients.TryGetValue(graph.EstateClientId, out var client)) {
                names[EstateClassification.ClientGraphProvider(graph.Id)] = client.DisplayName;
            }
        }

        return names;
    }

    private static string? ClientFor(SyncedRecord record, IReadOnlyDictionary<string, string> clientNames) {
        if (clientNames.TryGetValue(record.Provider, out var graphClient)) {
            return graphClient;
        }

        var externalId = EstateClientLink.AssociatedClientExternalId(record);
        if (externalId is null) {
            return null;
        }

        return clientNames.TryGetValue($"{record.Provider}:{externalId}", out var name) ? name : null;
    }

    private sealed record EstateStack(bool HasStackData, IReadOnlyList<StackProduct> Products);

    private sealed record StackProduct(string Tool, string? Device, string? Token, string? Client) {
        public IEnumerable<string> MatchTokens =>
            string.IsNullOrWhiteSpace(Token) ? [] : [Token];
    }
}

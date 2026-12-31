namespace mspdashboard.Integrations.Services;

/// <summary>
/// Maps stored snapshot resource types onto the estate pages.
/// Device types are the ones existing connectors and client-tenant Graph already write.
/// Planned catalog entries are listed so the tool set can grow without inventing syncs.
/// </summary>
internal static class EstateClassification {
    public static readonly HashSet<string> InventoryTypes = new(StringComparer.OrdinalIgnoreCase) {
        "devices",
        "agents",
        "configurations",
        "intuneDevices"
    };

    public static readonly HashSet<string> DeviceTypes = InventoryTypes;

    public static readonly HashSet<string> PeopleTypes = new(StringComparer.OrdinalIgnoreCase) {
        "users",
        "contacts"
    };

    public static readonly IReadOnlyList<PlannedCatalogTool> PlannedTools = [
        new("datto-rmm", "Datto RMM", "RMM"),
        new("connectwise-automate", "ConnectWise Automate", "RMM"),
        new("n-able-ncentral", "N-able N-central", "RMM"),
        new("tenable", "Tenable", "Vulnerability"),
        new("qualys", "Qualys", "Vulnerability"),
        new("rapid7", "Rapid7 InsightVM", "Vulnerability"),
        new("veeam", "Veeam", "Backup"),
        new("datto-bcdr", "Datto BCDR", "Backup"),
        new("proofpoint", "Proofpoint", "Email security"),
        new("mimecast", "Mimecast", "Email security"),
        new("screenconnect", "ScreenConnect", "Remote access")
    ];

    public static readonly IReadOnlyDictionary<string, string> ProviderDisplayNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            ["halopsa"] = "HaloPSA",
            ["ninjaone"] = "NinjaOne",
            ["microsoft-graph"] = "Microsoft Graph",
            ["huntress"] = "Huntress",
            ["connectwise"] = "ConnectWise PSA",
            ["autotask"] = "Autotask PSA",
            ["itglue"] = "IT Glue",
            ["quickbooks"] = "QuickBooks Online",
            ["datto-rmm"] = "Datto RMM",
            ["connectwise-automate"] = "ConnectWise Automate",
            ["n-able-ncentral"] = "N-able N-central",
            ["tenable"] = "Tenable",
            ["qualys"] = "Qualys",
            ["rapid7"] = "Rapid7 InsightVM",
            ["veeam"] = "Veeam",
            ["datto-bcdr"] = "Datto BCDR",
            ["proofpoint"] = "Proofpoint",
            ["mimecast"] = "Mimecast",
            ["screenconnect"] = "ScreenConnect"
        };

    public static readonly IReadOnlyDictionary<string, string> ProviderCategories =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            ["halopsa"] = "PSA",
            ["ninjaone"] = "RMM",
            ["microsoft-graph"] = "Identity",
            ["huntress"] = "Security",
            ["connectwise"] = "PSA",
            ["autotask"] = "PSA",
            ["itglue"] = "Documentation",
            ["quickbooks"] = "Accounting",
            ["datto-rmm"] = "RMM",
            ["connectwise-automate"] = "RMM",
            ["n-able-ncentral"] = "RMM",
            ["tenable"] = "Vulnerability",
            ["qualys"] = "Vulnerability",
            ["rapid7"] = "Vulnerability",
            ["veeam"] = "Backup",
            ["datto-bcdr"] = "Backup",
            ["proofpoint"] = "Email security",
            ["mimecast"] = "Email security",
            ["screenconnect"] = "Remote access"
        };

    public static string DisplayName(string provider) {
        if (provider.StartsWith(ClientGraphProviderPrefix, StringComparison.OrdinalIgnoreCase)) {
            return "Client Microsoft tenant";
        }

        return ProviderDisplayNames.TryGetValue(provider, out var name) ? name : provider;
    }

    public const string ClientGraphProviderPrefix = "cg-";

    public static string ClientGraphProvider(Guid connectionId) =>
        ClientGraphProviderPrefix + connectionId.ToString("N");

    public static string Category(string provider) {
        if (provider.StartsWith(ClientGraphProviderPrefix, StringComparison.OrdinalIgnoreCase)) {
            return "Identity";
        }

        return ProviderCategories.TryGetValue(provider, out var category) ? category : "Tool";
    }

    public static bool ConnectorAvailable(string provider) =>
        provider.StartsWith(ClientGraphProviderPrefix, StringComparison.OrdinalIgnoreCase) ||
        PlannedTools.All(t => !string.Equals(t.Provider, provider, StringComparison.OrdinalIgnoreCase));

    public static bool StoresSnapshots(string provider) =>
        ConnectorAvailable(provider) &&
        !string.Equals(provider, "halopsa", StringComparison.OrdinalIgnoreCase);

    public static bool IsClientRecord(string provider, string resourceType) {
        return (provider, resourceType.ToLowerInvariant()) switch {
            ("ninjaone", "organizations") => true,
            ("huntress", "organizations") => true,
            ("itglue", "organizations") => true,
            ("connectwise", "companies") => true,
            ("autotask", "companies") => true,
            ("quickbooks", "customers") => true,
            _ => false
        };
    }
}

internal sealed record PlannedCatalogTool(string Provider, string DisplayName, string Category);

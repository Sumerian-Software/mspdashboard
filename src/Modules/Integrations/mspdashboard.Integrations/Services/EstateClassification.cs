namespace mspdashboard.Integrations.Services;

/// <summary>
/// Maps stored snapshot resource types onto the estate pages.
/// Only types the first-wave sync already writes are listed.
/// </summary>
internal static class EstateClassification {
    public static readonly HashSet<string> InventoryTypes = new(StringComparer.OrdinalIgnoreCase) {
        "devices",
        "agents",
        "configurations"
    };

    public static readonly HashSet<string> PeopleTypes = new(StringComparer.OrdinalIgnoreCase) {
        "users",
        "contacts"
    };

    public static readonly IReadOnlyDictionary<string, string> ProviderDisplayNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            ["halopsa"] = "HaloPSA",
            ["ninjaone"] = "NinjaOne",
            ["microsoft-graph"] = "Microsoft Graph",
            ["huntress"] = "Huntress",
            ["connectwise"] = "ConnectWise PSA",
            ["autotask"] = "Autotask PSA",
            ["itglue"] = "IT Glue",
            ["quickbooks"] = "QuickBooks Online"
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
            ["quickbooks"] = "Accounting"
        };

    public static string DisplayName(string provider) =>
        ProviderDisplayNames.TryGetValue(provider, out var name) ? name : provider;

    public static string Category(string provider) =>
        ProviderCategories.TryGetValue(provider, out var category) ? category : "Tool";

    public static bool StoresSnapshots(string provider) =>
        !string.Equals(provider, "halopsa", StringComparison.OrdinalIgnoreCase);
}

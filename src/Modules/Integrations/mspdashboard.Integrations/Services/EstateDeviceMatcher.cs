using System.Text.Json;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Entities;

namespace mspdashboard.Integrations.Services;

/// <summary>
/// Matches stored device snapshots across tools and reports missing or unhealthy gaps.
/// Uses only fields already stored on the snapshot. No device is invented.
/// </summary>
internal static class EstateDeviceMatcher {
    private static readonly HashSet<string> IgnoredSerials = new(StringComparer.OrdinalIgnoreCase) {
        "unknown", "n/a", "na", "none", "null", "0", "not specified", "to be filled by o.e.m."
    };

    public static EstateGapListDto Build(IReadOnlyList<SyncedRecord> records) {
        var observations = records
            .Where(r => EstateClassification.DeviceTypes.Contains(r.ResourceType))
            .Select(Observe)
            .ToList();

        if (observations.Count == 0) {
            return new EstateGapListDto(false, 0, 0, 0, [], []);
        }

        var tools = observations
            .Select(o => o.Provider)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(p => new EstateGapToolDto(p, EstateClassification.DisplayName(p)))
            .OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var groups = Match(observations);
        var gaps = new List<EstateDeviceGapDto>();

        foreach (var group in groups) {
            var present = group
                .Select(o => o.Provider)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var displayName = group
                .Select(o => o.DisplayName)
                .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? group[0].MatchLabel;
            var matchLabel = group
                .Select(o => o.Serial ?? o.Hostname ?? o.Mac)
                .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? displayName;
            var presentNames = string.Join(
                ", ",
                present.Select(EstateClassification.DisplayName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase));

            if (tools.Count >= 2) {
                foreach (var tool in tools) {
                    if (present.Contains(tool.Provider)) {
                        continue;
                    }

                    gaps.Add(new EstateDeviceGapDto(
                        displayName,
                        matchLabel,
                        "missing",
                        tool.Provider,
                        tool.DisplayName,
                        presentNames,
                        $"Present in {presentNames} and missing in {tool.DisplayName}."));
                }
            }

            foreach (var observation in group.Where(o => o.Unhealthy)) {
                gaps.Add(new EstateDeviceGapDto(
                    displayName,
                    matchLabel,
                    "unhealthy",
                    observation.Provider,
                    observation.ProviderDisplayName,
                    presentNames,
                    observation.HealthDetail ?? $"{observation.ProviderDisplayName} reported this device as unhealthy."));
            }
        }

        return new EstateGapListDto(
            true,
            groups.Count,
            gaps.Count(g => g.Kind == "missing"),
            gaps.Count(g => g.Kind == "unhealthy"),
            tools,
            gaps
                .OrderBy(g => g.Kind == "missing" ? 0 : 1)
                .ThenBy(g => g.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.ToolDisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList());
    }

    private static List<List<DeviceObservation>> Match(List<DeviceObservation> observations) {
        var parent = Enumerable.Range(0, observations.Count).ToArray();

        int Find(int i) {
            while (parent[i] != i) {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }

            return i;
        }

        void Union(int a, int b) {
            a = Find(a);
            b = Find(b);
            if (a != b) {
                parent[b] = a;
            }
        }

        UnionByKey(observations, o => o.Serial, Find, Union);
        UnionByKey(observations, o => o.Mac, Find, Union);
        UnionByHostname(observations, Find, Union);

        return observations
            .Select((observation, index) => (observation, root: Find(index)))
            .GroupBy(x => x.root)
            .Select(g => g.Select(x => x.observation).ToList())
            .ToList();
    }

    private static void UnionByKey(
        List<DeviceObservation> observations,
        Func<DeviceObservation, string?> keySelector,
        Func<int, int> find,
        Action<int, int> union) {
        var first = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < observations.Count; i++) {
            var key = keySelector(observations[i]);
            if (key is null) {
                continue;
            }

            if (first.TryGetValue(key, out var other)) {
                union(i, other);
            } else {
                first[key] = i;
            }
        }
    }

    private static void UnionByHostname(
        List<DeviceObservation> observations,
        Func<int, int> find,
        Action<int, int> union) {
        var groups = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < observations.Count; i++) {
            var hostname = observations[i].Hostname;
            if (hostname is null) {
                continue;
            }

            if (!groups.TryGetValue(hostname, out var members)) {
                members = [];
                groups[hostname] = members;
            }

            members.Add(i);
        }

        foreach (var members in groups.Values) {
            for (var i = 1; i < members.Count; i++) {
                if (CanMerge(observations, find, members[0], members[i])) {
                    union(members[0], members[i]);
                }
            }
        }
    }

    private static bool CanMerge(
        List<DeviceObservation> observations,
        Func<int, int> find,
        int left,
        int right) {
        var leftRoot = find(left);
        var rightRoot = find(right);
        if (leftRoot == rightRoot) {
            return false;
        }

        var serials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var macs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < observations.Count; i++) {
            var root = find(i);
            if (root != leftRoot && root != rightRoot) {
                continue;
            }

            if (observations[i].Serial is not null) {
                serials.Add(observations[i].Serial!);
            }

            if (observations[i].Mac is not null) {
                macs.Add(observations[i].Mac!);
            }
        }

        return serials.Count <= 1 && macs.Count <= 1;
    }

    private static DeviceObservation Observe(SyncedRecord record) {
        var root = Parse(record.PayloadJson);
        var body = Body(root);
        var hostname = NormalizeHostname(FirstString(
            body,
            "hostname", "hostName", "host_name", "systemName", "dnsName", "netbiosName",
            "deviceName", "DeviceName", "computerName", "computer_dns_name", "name", "displayName",
            "DisplayName", "key_field", "inventory_number") ?? record.DisplayName);
        var serial = NormalizeSerial(FirstString(
            body, "serialNumber", "serial_number", "serial-number", "serial", "SerialNumber", "serialnumber"));
        var mac = NormalizeMac(FirstMac(body));
        var health = ReadHealth(body);

        return new DeviceObservation(
            record.Provider,
            EstateClassification.DisplayName(record.Provider),
            record.DisplayName,
            hostname,
            serial,
            mac,
            health.Unhealthy,
            health.Detail,
            serial ?? hostname ?? mac ?? record.DisplayName);
    }

    private static (bool Unhealthy, string? Detail) ReadHealth(JsonElement body) {
        if (TryBool(body, "accountEnabled", out var enabled) && !enabled) {
            return (true, "Directory account is disabled.");
        }

        if (TryBool(body, "inactive", out var inactive) && inactive) {
            return (true, "Reported inactive.");
        }

        if (TryBool(body, "offline", out var offline) && offline) {
            return (true, "Reported offline.");
        }

        if (TryBool(body, "isolated", out var isolated) && isolated) {
            return (true, "Reported isolated.");
        }

        var healthStatus = FirstString(body, "healthStatus", "health_status");
        if (healthStatus is not null &&
            (healthStatus.Equals("UNHEALTHY", StringComparison.OrdinalIgnoreCase) ||
             healthStatus.Equals("NEEDS_ATTENTION", StringComparison.OrdinalIgnoreCase) ||
             healthStatus.Equals("unhealthy", StringComparison.OrdinalIgnoreCase))) {
            return (true, $"Health status is {healthStatus}.");
        }

        var compliance = FirstString(body, "complianceState", "compliance_state");
        if (compliance is not null &&
            !compliance.Equals("compliant", StringComparison.OrdinalIgnoreCase) &&
            !compliance.Equals("unknown", StringComparison.OrdinalIgnoreCase) &&
            !compliance.Equals("notApplicable", StringComparison.OrdinalIgnoreCase)) {
            return (true, $"Compliance state is {compliance}.");
        }

        return (false, null);
    }

    private static JsonElement Parse(string payloadJson) {
        if (string.IsNullOrWhiteSpace(payloadJson)) {
            return default;
        }

        try {
            using var doc = JsonDocument.Parse(payloadJson);
            return doc.RootElement.Clone();
        } catch (JsonException) {
            return default;
        }
    }

    private static JsonElement Body(JsonElement root) {
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("attributes", out var attributes) &&
            attributes.ValueKind == JsonValueKind.Object) {
            return attributes;
        }

        return root;
    }

    private static string? FirstString(JsonElement element, params string[] names) {
        if (element.ValueKind != JsonValueKind.Object) {
            return null;
        }

        foreach (var name in names) {
            if (!element.TryGetProperty(name, out var property)) {
                continue;
            }

            if (property.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.GetString())) {
                return property.GetString();
            }

            if (property.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False) {
                return property.ToString();
            }
        }

        return null;
    }

    private static string? FirstMac(JsonElement element) {
        var direct = FirstString(element, "macAddress", "mac_address", "mac-address", "mac");
        if (!string.IsNullOrWhiteSpace(direct)) {
            return direct;
        }

        if (element.ValueKind != JsonValueKind.Object) {
            return null;
        }

        foreach (var name in new[] { "macAddresses", "mac_addresses" }) {
            if (!element.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.Array) {
                continue;
            }

            foreach (var item in property.EnumerateArray()) {
                if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString())) {
                    return item.GetString();
                }
            }
        }

        return null;
    }

    private static bool TryBool(JsonElement element, string name, out bool value) {
        value = false;
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var property)) {
            return false;
        }

        if (property.ValueKind is JsonValueKind.True or JsonValueKind.False) {
            value = property.GetBoolean();
            return true;
        }

        if (property.ValueKind == JsonValueKind.String && bool.TryParse(property.GetString(), out value)) {
            return true;
        }

        return false;
    }

    private static string? NormalizeHostname(string? value) {
        if (string.IsNullOrWhiteSpace(value)) {
            return null;
        }

        var trimmed = value.Trim().TrimEnd('.').ToLowerInvariant();
        var host = trimmed.Split('.', 2)[0];
        return string.IsNullOrWhiteSpace(host) ? null : host;
    }

    private static string? NormalizeSerial(string? value) {
        if (string.IsNullOrWhiteSpace(value)) {
            return null;
        }

        var trimmed = value.Trim();
        return IgnoredSerials.Contains(trimmed) ? null : trimmed.ToUpperInvariant();
    }

    private static string? NormalizeMac(string? value) {
        if (string.IsNullOrWhiteSpace(value)) {
            return null;
        }

        var hex = new string(value.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
        return hex.Length is 12 ? hex : null;
    }

    private sealed record DeviceObservation(
        string Provider,
        string ProviderDisplayName,
        string DisplayName,
        string? Hostname,
        string? Serial,
        string? Mac,
        bool Unhealthy,
        string? HealthDetail,
        string MatchLabel);
}

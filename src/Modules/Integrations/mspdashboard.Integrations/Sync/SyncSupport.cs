using System.Text.Json;
using System.Text.Json.Nodes;

namespace mspdashboard.Integrations.Sync;

public static class SyncSupport {
    public const int PageSize = 50;
    public const int MaxRecords = 200;
    public const int MaxPayloadChars = 8000;

    private static readonly HashSet<string> SensitiveNames = new(StringComparer.OrdinalIgnoreCase) {
        "password", "passwords", "secret", "clientSecret", "client_secret", "privateKey",
        "private_key", "apiKey", "api_key", "apiSecret", "token", "accessToken", "access_token",
        "refreshToken", "refresh_token", "otpSecret", "otp_secret"
    };

    public static List<JsonElement> ReadItems(JsonElement root, params string[] collectionNames) {
        if (root.ValueKind == JsonValueKind.Array) {
            return root.EnumerateArray().Select(e => e.Clone()).ToList();
        }

        if (root.ValueKind != JsonValueKind.Object) {
            return [];
        }

        foreach (var name in collectionNames) {
            if (root.TryGetProperty(name, out var collection) && collection.ValueKind == JsonValueKind.Array) {
                return collection.EnumerateArray().Select(e => e.Clone()).ToList();
            }
        }

        if (root.TryGetProperty("QueryResponse", out var query) && query.ValueKind == JsonValueKind.Object) {
            foreach (var name in collectionNames) {
                if (query.TryGetProperty(name, out var collection) && collection.ValueKind == JsonValueKind.Array) {
                    return collection.EnumerateArray().Select(e => e.Clone()).ToList();
                }
            }
        }

        return [];
    }

    public static string ExternalId(JsonElement item, int fallbackIndex) {
        foreach (var name in new[] { "id", "Id", "uid", "skuId" }) {
            if (TryReadString(item, name, out var value)) {
                return value;
            }
        }

        if (item.ValueKind == JsonValueKind.Object &&
            item.TryGetProperty("attributes", out var attributes)) {
            foreach (var name in new[] { "id", "Id" }) {
                if (TryReadString(attributes, name, out var value)) {
                    return value;
                }
            }
        }

        return $"row-{fallbackIndex}";
    }

    public static string DisplayName(JsonElement item) {
        if (item.ValueKind == JsonValueKind.Object &&
            item.TryGetProperty("attributes", out var attributes) &&
            attributes.ValueKind == JsonValueKind.Object) {
            var nested = FirstDisplay(attributes);
            if (!string.IsNullOrWhiteSpace(nested)) {
                return nested;
            }
        }

        var direct = FirstDisplay(item);
        return string.IsNullOrWhiteSpace(direct) ? ExternalId(item, 0) : direct;
    }

    public static string SanitizePayload(JsonElement item) {
        try {
            var node = JsonNode.Parse(item.GetRawText());
            StripSensitive(node);
            var json = node?.ToJsonString() ?? "{}";
            return json.Length <= MaxPayloadChars ? json : json[..MaxPayloadChars];
        } catch (JsonException) {
            return "{}";
        }
    }

    public static string CountsJson(IReadOnlyDictionary<string, int> counts) {
        return JsonSerializer.Serialize(counts);
    }

    public static Dictionary<string, int> ParseCounts(string? json) {
        if (string.IsNullOrWhiteSpace(json)) {
            return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        try {
            return JsonSerializer.Deserialize<Dictionary<string, int>>(json)
                   ?? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        } catch (JsonException) {
            return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static string? FirstDisplay(JsonElement item) {
        foreach (var name in new[] {
                     "displayName", "DisplayName", "name", "Name", "companyName", "CompanyName",
                     "deviceName", "DeviceName", "systemName", "hostname", "hostName", "userPrincipalName", "FullyQualifiedName",
                     "invoiceNumber", "DocNumber", "summary", "Summary", "title", "Title",
                     "key_field", "inventory_number",
                     "firstName", "FirstName"
                 }) {
            if (TryReadString(item, name, out var value)) {
                if (name is "firstName" or "FirstName") {
                    if (TryReadString(item, "lastName", out var last) ||
                        TryReadString(item, "LastName", out last)) {
                        return $"{value} {last}".Trim();
                    }
                }

                return value;
            }
        }

        return null;
    }

    private static bool TryReadString(JsonElement item, string name, out string value) {
        value = string.Empty;
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(name, out var property)) {
            return false;
        }

        if (property.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.GetString())) {
            value = property.GetString()!;
            return true;
        }

        if (property.ValueKind is JsonValueKind.Number) {
            value = property.ToString();
            return true;
        }

        return false;
    }

    private static void StripSensitive(JsonNode? node) {
        switch (node) {
            case JsonObject obj:
                foreach (var key in obj.Select(p => p.Key).ToList()) {
                    if (IsSensitive(key)) {
                        obj.Remove(key);
                    } else {
                        StripSensitive(obj[key]);
                    }
                }

                break;
            case JsonArray array:
                foreach (var child in array) {
                    StripSensitive(child);
                }

                break;
        }
    }

    private static bool IsSensitive(string name) {
        if (SensitiveNames.Contains(name)) {
            return true;
        }

        return name.Contains("password", StringComparison.OrdinalIgnoreCase)
               || name.Contains("secret", StringComparison.OrdinalIgnoreCase);
    }
}

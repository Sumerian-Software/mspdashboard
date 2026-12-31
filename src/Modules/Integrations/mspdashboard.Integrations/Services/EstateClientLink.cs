using System.Text.Json;
using mspdashboard.Integrations.Entities;

namespace mspdashboard.Integrations.Services;

/// <summary>
/// Reads the vendor client id already stored on a snapshot payload.
/// Missing links stay unassigned. No client name is invented here.
/// </summary>
internal static class EstateClientLink {
    public static string? AssociatedClientExternalId(SyncedRecord record) {
        if (EstateClassification.IsClientRecord(record.Provider, record.ResourceType)) {
            return record.ExternalId;
        }

        if (string.IsNullOrWhiteSpace(record.PayloadJson)) {
            return null;
        }

        try {
            using var doc = JsonDocument.Parse(record.PayloadJson);
            return Read(record.Provider, doc.RootElement);
        } catch (JsonException) {
            return null;
        }
    }

    private static string? Read(string provider, JsonElement root) {
        return provider.ToLowerInvariant() switch {
            "ninjaone" => FirstId(root, "organizationId", "organization_id", "clientId"),
            "huntress" => FirstId(root, "organization_id", "organizationId"),
            "itglue" => ItGlueOrganizationId(root),
            "connectwise" => NestedId(root, "company") ?? FirstId(root, "companyId"),
            "autotask" => FirstId(root, "companyID", "companyId", "CompanyID"),
            "quickbooks" => NestedId(root, "CustomerRef") ?? NestedId(root, "customerRef"),
            "halopsa" => FirstId(root, "client_id", "clientId"),
            _ => null
        };
    }

    private static string? ItGlueOrganizationId(JsonElement root) {
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("relationships", out var relationships) &&
            relationships.ValueKind == JsonValueKind.Object &&
            relationships.TryGetProperty("organization", out var organization) &&
            organization.ValueKind == JsonValueKind.Object &&
            organization.TryGetProperty("data", out var data)) {
            var nested = ReadIdValue(data);
            if (!string.IsNullOrWhiteSpace(nested)) {
                return nested;
            }
        }

        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("attributes", out var attributes)) {
            var fromAttributes = FirstId(attributes, "organization-id", "organization_id", "organizationId");
            if (!string.IsNullOrWhiteSpace(fromAttributes)) {
                return fromAttributes;
            }
        }

        return FirstId(root, "organization-id", "organization_id", "organizationId");
    }

    private static string? NestedId(JsonElement root, string name) {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var nested)) {
            return null;
        }

        return ReadIdValue(nested) ?? FirstId(nested, "id", "Id", "value");
    }

    private static string? FirstId(JsonElement element, params string[] names) {
        if (element.ValueKind != JsonValueKind.Object) {
            return null;
        }

        foreach (var name in names) {
            if (element.TryGetProperty(name, out var property)) {
                var value = ReadIdValue(property);
                if (!string.IsNullOrWhiteSpace(value)) {
                    return value;
                }
            }
        }

        return null;
    }

    private static string? ReadIdValue(JsonElement property) {
        return property.ValueKind switch {
            JsonValueKind.String when !string.IsNullOrWhiteSpace(property.GetString()) => property.GetString(),
            JsonValueKind.Number => property.ToString(),
            JsonValueKind.Object => FirstId(property, "id", "Id", "value"),
            _ => null
        };
    }
}

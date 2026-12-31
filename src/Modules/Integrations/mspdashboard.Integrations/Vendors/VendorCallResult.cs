namespace mspdashboard.Integrations.Vendors;

public sealed record VendorCallResult(
    bool Connected,
    string? FailureCode,
    string Message,
    string? LiveFact) {
    public static VendorCallResult Success(string vendor, string liveFact) {
        return new VendorCallResult(true, null, $"Connected to {vendor}.", liveFact);
    }

    public static VendorCallResult Failure(string failureCode, string message) {
        return new VendorCallResult(false, failureCode, message, null);
    }
}

public sealed record SyncedDraft(
    string ResourceType,
    string ExternalId,
    string DisplayName,
    string PayloadJson);

public sealed record VendorSyncResult(
    bool Succeeded,
    string? FailureCode,
    string Message,
    IReadOnlyDictionary<string, int> Counts,
    IReadOnlyList<SyncedDraft> Records) {
    public static VendorSyncResult Success(string vendor, IReadOnlyDictionary<string, int> counts, IReadOnlyList<SyncedDraft> records) {
        var summary = string.Join(", ", counts.Select(c => $"{c.Value} {c.Key}"));
        return new VendorSyncResult(true, null, $"{vendor} sync stored {summary}.", counts, records);
    }

    public static VendorSyncResult Failure(string failureCode, string message) {
        return new VendorSyncResult(
            false,
            failureCode,
            message,
            new Dictionary<string, int>(),
            []);
    }
}

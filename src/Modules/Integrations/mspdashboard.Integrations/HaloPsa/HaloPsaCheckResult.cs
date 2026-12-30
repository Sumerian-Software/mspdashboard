namespace mspdashboard.Integrations.HaloPsa;

public sealed record HaloPsaCheckResult(
    bool Connected,
    string? FailureCode,
    string Message,
    string? LiveFact) {
    public static HaloPsaCheckResult Success(string liveFact) {
        return new HaloPsaCheckResult(true, null, "Connected to HaloPSA.", liveFact);
    }

    public static HaloPsaCheckResult Failure(string failureCode, string message) {
        return new HaloPsaCheckResult(false, failureCode, message, null);
    }
}

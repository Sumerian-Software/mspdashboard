namespace mspdashboard.Integrations.Contracts;

/// <summary>
/// One public advisory matched to a product or vendor already present in the estate.
/// Descriptions, exploit steps, and reproduction detail are not included.
/// </summary>
public sealed record EstateThreatDto(
    string Title,
    string AffectedProduct,
    string? Severity,
    string SourceName,
    string SourceUrl,
    IReadOnlyList<string> Tools,
    IReadOnlyList<string> Clients,
    IReadOnlyList<string> Devices);

public sealed record EstateThreatListDto(
    bool HasStackData,
    bool FeedSucceeded,
    string? FeedFailure,
    string SourceName,
    string SourceUrl,
    int MatchCount,
    IReadOnlyList<EstateThreatDto> Threats);

namespace mspdashboard.Host.Features.Health;

public record HealthResponse(
    string Status,
    DateTime Timestamp,
    string Cache,
    string Database
);

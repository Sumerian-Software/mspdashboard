using mspdashboard.Integrations.Features.HaloPsa;

namespace mspdashboard.Integrations.Services;

public interface IHaloPsaAdminService {
    bool HasTenantContext { get; }

    Task<HaloPsaConnectionDto?> GetAsync(CancellationToken cancellationToken);

    Task<HaloPsaConnectionStatusDto> GetStatusAsync(CancellationToken cancellationToken);

    Task<(HaloPsaConnectionDto? Connection, string? Error)> SaveAsync(
        SaveHaloPsaConnectionRequest request,
        CancellationToken cancellationToken);

    Task<(HaloPsaCheckResponse? Result, string? Error)> CheckAsync(CancellationToken cancellationToken);
}

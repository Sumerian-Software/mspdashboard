using mspdashboard.Integrations.Features.FirstWave;
using mspdashboard.Integrations.Features.HaloPsa;

namespace mspdashboard.Integrations.Services;

public sealed class IntegrationsCatalogService {
    private readonly IHaloPsaAdminService _halo;
    private readonly NinjaOneAdminService _ninja;
    private readonly MicrosoftGraphAdminService _graph;
    private readonly HuntressAdminService _huntress;
    private readonly ConnectWiseAdminService _connectWise;
    private readonly AutotaskAdminService _autotask;
    private readonly ItGlueAdminService _itGlue;
    private readonly QuickBooksAdminService _quickBooks;

    public IntegrationsCatalogService(
        IHaloPsaAdminService halo,
        NinjaOneAdminService ninja,
        MicrosoftGraphAdminService graph,
        HuntressAdminService huntress,
        ConnectWiseAdminService connectWise,
        AutotaskAdminService autotask,
        ItGlueAdminService itGlue,
        QuickBooksAdminService quickBooks) {
        _halo = halo;
        _ninja = ninja;
        _graph = graph;
        _huntress = huntress;
        _connectWise = connectWise;
        _autotask = autotask;
        _itGlue = itGlue;
        _quickBooks = quickBooks;
    }

    public bool HasTenantContext => _halo.HasTenantContext;

    public async Task<IntegrationsCatalogDto> GetAsync(CancellationToken cancellationToken) {
        var halo = await _halo.GetStatusAsync(cancellationToken);
        var items = new List<VendorStatusDto> {
            new(
                "halopsa",
                "HaloPSA",
                halo.Configured,
                halo.Connected,
                halo.FailureCode,
                halo.Message,
                halo.LiveFact,
                halo.LastCheckedAt,
                halo.LastSyncSucceeded,
                halo.LastSyncMessage,
                halo.LastSyncCounts,
                halo.LastSyncedAt),
            await _ninja.GetStatusAsync(cancellationToken),
            await _graph.GetStatusAsync(cancellationToken),
            await _huntress.GetStatusAsync(cancellationToken),
            await _connectWise.GetStatusAsync(cancellationToken),
            await _autotask.GetStatusAsync(cancellationToken),
            await _itGlue.GetStatusAsync(cancellationToken),
            await _quickBooks.GetStatusAsync(cancellationToken)
        };

        foreach (var planned in EstateClassification.PlannedTools) {
            items.Add(new VendorStatusDto(
                planned.Provider,
                planned.DisplayName,
                false,
                null,
                null,
                "Connector not available yet.",
                null,
                null,
                null,
                null,
                null,
                null,
                false));
        }

        return new IntegrationsCatalogDto(items);
    }
}

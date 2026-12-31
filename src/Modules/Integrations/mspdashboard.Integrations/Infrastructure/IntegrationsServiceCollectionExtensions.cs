using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using mspdashboard.Integrations.Contracts;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.HaloPsa;
using mspdashboard.Integrations.Http;
using mspdashboard.Integrations.Security;
using mspdashboard.Integrations.Services;
using mspdashboard.Integrations.Vendors.Autotask;
using mspdashboard.Integrations.Vendors.ConnectWise;
using mspdashboard.Integrations.Vendors.Huntress;
using mspdashboard.Integrations.Vendors.ItGlue;
using mspdashboard.Integrations.Vendors.MicrosoftGraph;
using mspdashboard.Integrations.Vendors.NinjaOne;
using mspdashboard.Integrations.Vendors.QuickBooks;

namespace mspdashboard.Integrations.Infrastructure;

public static class IntegrationsServiceCollectionExtensions {
    public static IServiceCollection AddIntegrations(
        this IServiceCollection services,
        IConfiguration configuration) {
        services.AddHttpContextAccessor();
        services.AddSingleton<HaloPsaSecretProtector>();
        services.AddSingleton<IntegrationSecretProtector>();
        services.AddScoped<HuntressApiKeyRewriter>();
        services.AddScoped<IntegrationsTenantResolver>();
        services.AddScoped<IHaloPsaAdminService, HaloPsaAdminService>();
        services.AddScoped<FirstWaveConnectionStore>();
        services.AddScoped<NinjaOneAdminService>();
        services.AddScoped<MicrosoftGraphAdminService>();
        services.AddScoped<HuntressAdminService>();
        services.AddScoped<ConnectWiseAdminService>();
        services.AddScoped<AutotaskAdminService>();
        services.AddScoped<ItGlueAdminService>();
        services.AddScoped<QuickBooksAdminService>();
        services.AddScoped<IntegrationsCatalogService>();
        services.AddScoped<IEstateQuery, EstateQueryService>();
        services.AddScoped<IClientMapping, ClientMappingService>();
        services.AddScoped<IClientGraphConnections, ClientGraphConnectionService>();
        services.AddScoped<IThreatQuery, ThreatQueryService>();
        services.AddSingleton<CisaKevCatalog>();
        services.AddSingleton<NvdSeverityCatalog>();
        services.AddHttpClient(HaloPsaClient.HttpClientName, client => {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        });
        foreach (var name in new[] {
                     NinjaOneClient.HttpClientName,
                     MicrosoftGraphClient.HttpClientName,
                     HuntressClient.HttpClientName,
                     ConnectWiseClient.HttpClientName,
                     AutotaskClient.HttpClientName,
                     ItGlueClient.HttpClientName,
                     QuickBooksClient.HttpClientName
                 }) {
            services.AddHttpClient(name, client => {
                client.Timeout = TimeSpan.FromSeconds(20);
                client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            });
        }

        services.AddHttpClient(CisaKevCatalog.HttpClientName, client => {
            client.Timeout = TimeSpan.FromSeconds(45);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        });
        services.AddHttpClient(NvdSeverityCatalog.HttpClientName, client => {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        });

        services.AddScoped<HaloPsaClient>();
        services.AddScoped<VendorHttp>();
        services.AddScoped<NinjaOneClient>();
        services.AddScoped<MicrosoftGraphClient>();
        services.AddScoped<HuntressClient>();
        services.AddScoped<ConnectWiseClient>();
        services.AddScoped<AutotaskClient>();
        services.AddScoped<ItGlueClient>();
        services.AddScoped<QuickBooksClient>();

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        services.AddDbContext<IntegrationsDbContext>(options => {
            options.UseNpgsql(connectionString, npgsql => {
                npgsql.MigrationsAssembly(typeof(IntegrationsDbContext).Assembly.GetName().Name);
                npgsql.MigrationsHistoryTable("__EFMigrationsHistoryIntegrations");
            });
        }, optionsLifetime: ServiceLifetime.Singleton);

        return services;
    }
}

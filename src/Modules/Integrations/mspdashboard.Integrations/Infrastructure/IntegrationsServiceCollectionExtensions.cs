using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.HaloPsa;
using mspdashboard.Integrations.Security;
using mspdashboard.Integrations.Services;

namespace mspdashboard.Integrations.Infrastructure;

public static class IntegrationsServiceCollectionExtensions {
    public static IServiceCollection AddIntegrations(
        this IServiceCollection services,
        IConfiguration configuration) {
        services.AddDataProtection();
        services.AddHttpContextAccessor();
        services.AddSingleton<HaloPsaSecretProtector>();
        services.AddScoped<IntegrationsTenantResolver>();
        services.AddScoped<IHaloPsaAdminService, HaloPsaAdminService>();
        services.AddHttpClient(HaloPsaClient.HttpClientName, client => {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        });
        services.AddScoped<HaloPsaClient>();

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

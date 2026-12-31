using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;

namespace mspdashboard.Host.Infrastructure;

public static class HostProductionExtensions {
    public static WebApplicationBuilder AddDashboardDataProtection(this WebApplicationBuilder builder) {
        var dataProtection = builder.Services.AddDataProtection()
            .SetApplicationName("mspdashboard");

        var keysPath = builder.Configuration["DataProtection:KeysPath"];
        if (string.IsNullOrWhiteSpace(keysPath)) {
            return builder;
        }

        var resolved = Path.IsPathRooted(keysPath)
            ? keysPath
            : Path.Combine(builder.Environment.ContentRootPath, keysPath);
        Directory.CreateDirectory(resolved);
        dataProtection.PersistKeysToFileSystem(new DirectoryInfo(resolved));
        return builder;
    }

    public static WebApplicationBuilder AddDashboardForwardedHeaders(this WebApplicationBuilder builder) {
        if (!builder.Configuration.GetValue("ForwardedHeaders:Enabled", false)) {
            return builder;
        }

        builder.Services.Configure<ForwardedHeadersOptions>(options => {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto
                | ForwardedHeaders.XForwardedHost;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });
        return builder;
    }

    public static WebApplication UseDashboardForwardedHeaders(this WebApplication app) {
        if (app.Configuration.GetValue("ForwardedHeaders:Enabled", false)) {
            app.UseForwardedHeaders();
        }

        return app;
    }
}

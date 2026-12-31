namespace mspdashboard.Host.Infrastructure;

public static class DashboardCorsExtensions {
    public static WebApplicationBuilder AddDashboardCors(this WebApplicationBuilder builder) {
        builder.Services.AddCors(options => {
            options.AddDefaultPolicy(policy => {
                policy.AllowAnyMethod()
                    .AllowAnyHeader()
                    .AllowCredentials();

                if (builder.Environment.IsDevelopment()) {
                    policy.WithOrigins(
                            "http://localhost:8080",
                            "http://localhost:5080",
                            "http://localhost:5090",
                            "http://localhost:5000",
                            "https://localhost:5001")
                        .SetIsOriginAllowedToAllowWildcardSubdomains();
                    return;
                }

                var configured = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
                var origins = configured
                    .Where(origin => !string.IsNullOrWhiteSpace(origin))
                    .Select(origin => origin.Trim().TrimEnd('/'))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                if (origins.Length == 0) {
                    // Same-origin browser calls do not need CORS. Cross-origin credentialed
                    // requests are denied unless Cors:AllowedOrigins is set.
                    policy.SetIsOriginAllowed(_ => false);
                    return;
                }

                policy.WithOrigins(origins);
            });
        });

        return builder;
    }
}

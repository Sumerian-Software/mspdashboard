using JasperFx;
using JasperFx.CodeGeneration.Model;
using Microsoft.EntityFrameworkCore;
using mspdashboard.Core.Contracts;
using mspdashboard.Core.Data;
using mspdashboard.Core.Features.Tenants;
using mspdashboard.Core.Infrastructure;
using mspdashboard.Host.Authentication;
using mspdashboard.Host.Email;
using mspdashboard.Host.Infrastructure;
using mspdashboard.Host.Middleware;
using mspdashboard.Host.Services;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Infrastructure;
using mspdashboard.Integrations.Data;
using mspdashboard.Integrations.Features.HaloPsa;
using mspdashboard.Integrations.Infrastructure;
using mspdashboard.Integrations.Security;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.FluentValidation;
using Wolverine.Http;
using Wolverine.Http.FluentValidation;
using Wolverine.Postgresql;

var builder = WebApplication.CreateBuilder(args);

builder.AddDashboardDataProtection();
builder.AddDashboardForwardedHeaders();
builder.Services.AddEndpointsApiExplorer();
builder.AddDashboardSwagger();
builder.Services.AddDashboardIdentity(builder.Configuration, builder.Environment);
builder.AddDashboardEmail();
builder.AddDashboardAuthentication();
builder.Services.AddScoped<IExternalLoginService, ExternalLoginService>();
builder.Services.AddWolverineHttp();
builder.Services.AddRazorPages();
builder.AddDashboardCors();
builder.AddDashboardRateLimiting();

builder.Services.AddCoreInfrastructure(builder.Configuration);
builder.Services.AddIntegrations(builder.Configuration);

var postgres = builder.Configuration.GetConnectionString("DefaultConnection");

builder.Host.UseWolverine(opts => {
    opts.Discovery.IncludeAssembly(typeof(Program).Assembly);
    opts.Discovery.IncludeAssembly(typeof(CreateTenantHandler).Assembly);
    opts.Discovery.IncludeAssembly(typeof(mspdashboard.Identity.Features.Tenants.TenantCreatedHandler).Assembly);
    opts.Discovery.IncludeAssembly(typeof(HaloPsaConnectionCheckedHandler).Assembly);
    // ASP.NET Identity managers resolve IServiceProvider internally.
    opts.ServiceLocationPolicy = ServiceLocationPolicy.AlwaysAllowed;

    opts.Policies.UseDurableLocalQueues();
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
    opts.Policies.AutoApplyTransactions();
    opts.UseEntityFrameworkCoreTransactions();

    // Discovers the AbstractValidator<T> classes in the included assemblies.
    opts.UseFluentValidation();

    if (string.IsNullOrWhiteSpace(postgres)) {
        return;
    }

    // Self-host boots in Production against an empty database.
    // Wolverine owns this schema. EF migrations do not create it.
    opts.AutoBuildMessageStorageOnStartup = AutoCreate.CreateOrUpdate;

    opts.PersistMessagesWithPostgresql(postgres, "wolverine")
        .EnableMessageTransport(transport => {
            transport.TransportSchemaName("wolverine_queues");
            transport.EnableDeterministicQueueOrdering();
        });

    opts.PublishMessage<TenantCreatedEvent>()
        .ToPostgresqlQueue("tenant-created");

    opts.ListenToPostgresqlQueue("tenant-created")
        .Sequential()
        .UseDurableInbox();
});

var app = builder.Build();
app.LogDashboardEmailMode();

if (app.Environment.IsDevelopment()) {
    app.UseSwagger();
    app.UseSwaggerUI();
}

try {
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var identityDb = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    var integrationsDb = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
    if (db.Database.IsRelational() &&
        db.Database.ProviderName?.Contains("Npgsql", StringComparison.Ordinal) == true) {
        await db.Database.MigrateAsync();
        await identityDb.Database.MigrateAsync();
        await integrationsDb.Database.MigrateAsync();
    } else if ((app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing")) &&
               db.Database.IsRelational() &&
               db.Database.ProviderName?.Contains("Sqlite", StringComparison.Ordinal) == true) {
        await ModuleDatabaseInitializer.EnsureSqliteTablesAsync(scope.ServiceProvider);
    }

    if (integrationsDb.Database.IsRelational()) {
        var rewritten = await scope.ServiceProvider
            .GetRequiredService<HuntressApiKeyRewriter>()
            .RewriteStoredKeysAsync();
        if (rewritten > 0) {
            app.Logger.LogInformation("Protected {Count} stored Huntress API keys.", rewritten);
        }
    }

    if (app.Environment.IsDevelopment() && app.Configuration.GetValue("SeedDemoData", true)) {
        await DevDataSeeder.SeedAsync(app.Services, app.Logger);
    }

    if (db.Database.IsRelational() &&
        db.Database.ProviderName?.Contains("Npgsql", StringComparison.Ordinal) == true) {
        await RbacStartup.EnsureAllTenantsAsync(scope.ServiceProvider);
    }
} catch (Exception ex) when (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing")) {
    app.Logger.LogWarning(ex, "Database migration or seed skipped.");
} catch (Exception ex) {
    app.Logger.LogCritical(ex, "Database migration failed. The host will not start.");
    throw;
}

app.UseDashboardForwardedHeaders();
if (!app.Environment.IsDevelopment()) {
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();
app.UseCors();
app.UseRateLimiter();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthentication();
app.UseMiddleware<ClaimTenantResolutionMiddleware>();
app.UseMiddleware<RequireTenantContextMiddleware>();
app.UseAuthorization();

app.MapWolverineEndpoints(opts => {
    // Validates request bodies with FluentValidation and returns ProblemDetails 400 on failure.
    opts.UseFluentValidationProblemDetailMiddleware();
});
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program {
}

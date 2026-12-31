using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Authorization;
using mspdashboard.Identity.Authorization;
using mspdashboard.Identity.Contracts;
using mspdashboard.Identity.Data;
using mspdashboard.Identity.Entities;
using mspdashboard.Identity.Security;
using mspdashboard.Identity.Services;

namespace mspdashboard.Identity.Infrastructure;

public static class IdentityServiceCollectionExtensions {
    public static IServiceCollection AddDashboardIdentity(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment) {
        services.AddHttpContextAccessor();
        services.AddSingleton<SsoSecretProtector>();
        services.AddScoped<IPortalAuthService, PortalAuthService>();
        services.AddScoped<ISsoAdminService, SsoAdminService>();
        services.AddScoped<IApiKeyService, ApiKeyService>();
        services.AddScoped<ISetupService, SetupService>();
        services.AddScoped<ITenantContextAccessor, TenantContextAccessor>();
        services.AddScoped<ISsoProviderRuntime, SsoProviderRuntime>();
        services.AddScoped<IApiKeyAuthenticator, ApiKeyAuthenticator>();
        services.AddScoped<IPermissionChecker, PermissionChecker>();
        services.AddScoped<IRbacBootstrap, RbacBootstrap>();
        services.AddScoped<IRbacAdminService, RbacAdminService>();
        services.AddScoped<IAuthEmailService, AuthEmailService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, AnyPermissionAuthorizationHandler>();
        services.AddOptions<SetupOptions>().BindConfiguration(SetupOptions.SectionName);

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        services.AddDbContext<IdentityDbContext>(options => {
            options.UseNpgsql(connectionString, npgsql => {
                npgsql.MigrationsAssembly(typeof(IdentityDbContext).Assembly.GetName().Name);
                npgsql.MigrationsHistoryTable("__EFMigrationsHistoryIdentity");
            });
        }, optionsLifetime: ServiceLifetime.Singleton);

        services
            .AddIdentity<ApplicationUser, IdentityRole<Guid>>(options => {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.SignIn.RequireConfirmedAccount = false;
                options.SignIn.RequireConfirmedEmail = false;
            })
            .AddEntityFrameworkStores<IdentityDbContext>()
            .AddDefaultTokenProviders();

        services.ConfigureApplicationCookie(options => {
            options.Cookie.Name = "mspdashboard.auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
            options.Events.OnRedirectToLogin = context => {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context => {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        return services;
    }
}

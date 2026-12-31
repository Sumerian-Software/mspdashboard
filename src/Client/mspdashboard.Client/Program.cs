using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using mspdashboard.Client;
using mspdashboard.Client.Auth;
using mspdashboard.Client.Estate;
using mspdashboard.Client.Theme;
using mspdashboard.Shared;
using Microsoft.AspNetCore.Authorization;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddTransient<TenantHeaderHandler>();
builder.Services.AddHttpClient("Portal", client => {
        client.BaseAddress = new Uri(builder.HostEnvironment.BaseAddress);
    })
    .AddHttpMessageHandler<TenantHeaderHandler>();
builder.Services.AddScoped(sp => sp.GetRequiredService<IHttpClientFactory>().CreateClient("Portal"));

builder.Services.AddScoped<PortalAuthStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<PortalAuthStateProvider>());
builder.Services.AddScoped<AuthApiClient>();
builder.Services.AddScoped<EstateClientFilter>();
builder.Services.AddScoped<ThemeState>();
builder.Services.AddAuthorizationCore(options => {
    foreach (var permission in Permissions.Catalog) {
        var key = permission.Key;
        options.AddPolicy(PermissionPolicies.For(key), policy => policy.RequireClaim(Permissions.ClaimType, key));
    }

    options.AddPolicy(
        PermissionPolicies.Any(Permissions.BillingManage, Permissions.IntegrationsManage),
        policy => policy.RequireAssertion(context =>
            context.User.HasClaim(Permissions.ClaimType, Permissions.BillingManage) ||
            context.User.HasClaim(Permissions.ClaimType, Permissions.IntegrationsManage)));
    options.AddPolicy(
        PermissionPolicies.Any(Permissions.BillingRead, Permissions.ToolsRead, Permissions.IntegrationsManage),
        policy => policy.RequireAssertion(context =>
            context.User.HasClaim(Permissions.ClaimType, Permissions.BillingRead) ||
            context.User.HasClaim(Permissions.ClaimType, Permissions.ToolsRead) ||
            context.User.HasClaim(Permissions.ClaimType, Permissions.IntegrationsManage)));
    options.AddPolicy(
        PermissionPolicies.Any(Permissions.UsersRead, Permissions.UsersManage),
        policy => policy.RequireAssertion(context =>
            context.User.HasClaim(Permissions.ClaimType, Permissions.UsersRead) ||
            context.User.HasClaim(Permissions.ClaimType, Permissions.UsersManage)));
    options.AddPolicy(
        PermissionPolicies.Any(Permissions.UsersManage, Permissions.RolesManage),
        policy => policy.RequireAssertion(context =>
            context.User.HasClaim(Permissions.ClaimType, Permissions.UsersManage) ||
            context.User.HasClaim(Permissions.ClaimType, Permissions.RolesManage)));
    options.AddPolicy(
        PermissionPolicies.Any(Permissions.ToolsRead, Permissions.IntegrationsManage),
        policy => policy.RequireAssertion(context =>
            context.User.HasClaim(Permissions.ClaimType, Permissions.ToolsRead) ||
            context.User.HasClaim(Permissions.ClaimType, Permissions.IntegrationsManage)));
});
builder.Services.AddMudServices();

await builder.Build().RunAsync();

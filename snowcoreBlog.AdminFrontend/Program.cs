using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using snowcoreBlog.AdminFrontend.Components;
using snowcoreBlog.AdminFrontend.Extensions;
using snowcoreBlog.AdminFrontend.Middleware;
using snowcoreBlog.AdminFrontend.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseDefaultServiceProvider(static (c, opts) =>
{
    opts.ValidateScopes = true;
    opts.ValidateOnBuild = true;
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Blazor auth pipeline: pages default to [Authorize] (via _Imports.razor) and
// Routes.razor redirects unauthenticated navigation to /login. The provider
// decodes the admin cookie JWT for UI gating only — the gateway's AdminScheme
// remains the real enforcement point.
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, AdminAuthenticationStateProvider>();

// Pages carry [Authorize] (via _Imports.razor), so document requests run
// through the authorization middleware — which resolves the principal and
// handles challenges through authentication services. Authenticate from the
// same admin access cookie the UI state provider reads (decoded without
// signature validation — the gateway's AdminScheme stays the real enforcement
// point); challenges bounce to /login instead of throwing.
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = AdminCookieAuthenticationHandler.SchemeName;
    options.DefaultAuthenticateScheme = AdminCookieAuthenticationHandler.SchemeName;
    options.DefaultChallengeScheme = AdminCookieAuthenticationHandler.SchemeName;
})
.AddScheme<AuthenticationSchemeOptions, AdminCookieAuthenticationHandler>(AdminCookieAuthenticationHandler.SchemeName, null);

builder.Services.AddAdminClient(builder.Configuration);
// Server-side admin data access: gateway HttpClients (cookie propagation) + scoped services.
builder.Services.AddAdminDataClients();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.MapStaticAssets();
app.UseMiddleware<ApplyBasePathMiddleware>();
app.UseMiddleware<RequireAdminSignInMiddleware>();

app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();

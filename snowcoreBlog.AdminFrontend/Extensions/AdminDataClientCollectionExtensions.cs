using Apizr;
using Apizr.Configuring;
using snowcoreBlog.AdminFrontend.Handlers;
using snowcoreBlog.AdminFrontend.Services.AdminApi.Api;

namespace snowcoreBlog.AdminFrontend.Extensions;

public static class AdminDataClientCollectionExtensions
{
    /// <summary>
    /// Host-side Apizr managers for the admin APIs. The handler forwards the
    /// browser's auth cookie and relays Set-Cookie responses; the primary
    /// handler must not keep its own cookie jar.
    /// </summary>
    public static IServiceCollection AddAdminDataClients(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddTransient<AdminCookiesPropagationHandler>();

        RegisterManager<IAdminReadersApi>(services, "https://localhost/api/readers");
        RegisterManager<IAdminAuthorsApi>(services, "https://localhost/api/authors");
        RegisterManager<IAdminArticlesApi>(services, "https://localhost/api/articles");
        RegisterManager<IAdminDocumentsApi>(services, "https://localhost/api/documents");
        RegisterManager<IAdminNotificationsApi>(services, "https://localhost/api/notifications");
        RegisterManager<IApiAccessRestrictionsAdminApi>(services, "https://localhost/api/access");
        RegisterManager<IAdminsApi>(services, "https://localhost/api/admins");

        return services;
    }

    private static void RegisterManager<TApi>(IServiceCollection services, string baseAddress)
        where TApi : class
    {
        services.AddApizr(
            registry => registry.AddManagerFor<TApi>(),
            options => options
                .WithBaseAddress(baseAddress)
                // PRIMARY handler must be the cookie-disabled HttpClientHandler.
                // Apizr's WithHttpMessageHandler<THandler>() generic replaces the
                // PRIMARY slot — putting the propagation handler there dropped
                // this config and the default cookie jar SWALLOWED the gateway
                // Set-Cookie before the relay could read it (login never
                // reached the browser). The relay belongs in the ADDITIONAL
                // delegating-handler slot instead.
                .WithHttpMessageHandler(static _ => new HttpClientHandler { UseCookies = false })
                .WithDelegatingHandler<AdminCookiesPropagationHandler>(ApizrDuplicateStrategy.Ignore));
    }
}

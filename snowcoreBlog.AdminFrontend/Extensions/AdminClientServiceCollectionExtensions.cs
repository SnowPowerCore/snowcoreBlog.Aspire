using Microsoft.FluentUI.AspNetCore.Components;
using snowcoreBlog.AdminFrontend.Services;

namespace snowcoreBlog.AdminFrontend.Extensions;

/// <summary>
/// Shared service registration for the admin portal (single server-only
/// project). Admin module registrations (readers, authors, articles,
/// documents, api access restrictions) will be added here as features land.
/// </summary>
public static class AdminClientServiceCollectionExtensions
{
    public static IServiceCollection AddAdminClient(this IServiceCollection serviceCollection, IConfiguration configuration)
    {
        serviceCollection.AddFluentUIComponents();
        serviceCollection.AddScoped<ThemeService>();
        return serviceCollection;
    }
}

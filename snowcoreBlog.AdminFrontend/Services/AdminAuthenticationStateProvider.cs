using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace snowcoreBlog.AdminFrontend.Services;

/// <summary>
/// Builds Blazor auth state from the admin access cookie via the shared
/// <see cref="AdminCookieClaimsReader"/> — the same cookie the
/// AdminCookieAuthenticationHandler authenticates document requests from.
/// </summary>
public sealed class AdminAuthenticationStateProvider(IHttpContextAccessor httpContextAccessor) : AuthenticationStateProvider
{
    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var principal = ReadAdminPrincipal();
        return Task.FromResult(new AuthenticationState(principal));
    }

    private ClaimsPrincipal ReadAdminPrincipal()
    {
        var context = httpContextAccessor.HttpContext;
        if (context is not default(HttpContext)
            && context.Request.Cookies.TryGetValue(AdminCookieClaimsReader.AdminAccessTokenCookieName, out var token)
            && AdminCookieClaimsReader.TryReadAdminClaims(token, out var claims))
        {
            return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "AdminCookie"));
        }

        return new ClaimsPrincipal(new ClaimsIdentity());
    }
}

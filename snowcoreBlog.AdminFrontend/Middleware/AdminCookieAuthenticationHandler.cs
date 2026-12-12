using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using snowcoreBlog.AdminFrontend.Services;

namespace snowcoreBlog.AdminFrontend.Middleware;

/// <summary>
/// Authenticates document requests from the admin access cookie so the
/// authorization middleware ([Authorize] on every page via _Imports.razor) can
/// resolve the principal and handle challenges — the host registers no other
/// authentication services (the gateway's AdminScheme stays the real
/// enforcement point). Expired/malformed cookies yield an unauthenticated
/// principal; the challenge redirects to the sign-in page (the same bounce
/// RequireAdminSignInMiddleware performs for missing cookies).
/// </summary>
public sealed class AdminCookieAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "AdminCookie";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.Request.Cookies.TryGetValue(AdminCookieClaimsReader.AdminAccessTokenCookieName, out var token)
            && AdminCookieClaimsReader.TryReadAdminClaims(token, out var claims))
        {
            var identity = new ClaimsIdentity(claims, authenticationType: SchemeName);
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }

        return Task.FromResult(AuthenticateResult.NoResult());
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Redirect($"{Request.PathBase}/login");
        return Task.CompletedTask;
    }
}

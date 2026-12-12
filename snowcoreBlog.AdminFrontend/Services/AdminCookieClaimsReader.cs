using System.Buffers.Text;
using System.Security.Claims;
using System.Text.Json;

namespace snowcoreBlog.AdminFrontend.Services;

/// <summary>
/// Shared decoding of the admin access cookie (the HMAC JWS minted by the
/// backend AdminsManagement service, issuer "admin") into claims, consumed by
/// both the Blazor <see cref="AdminAuthenticationStateProvider"/> and the
/// <see cref="AdminCookieAuthenticationHandler"/>. Claims are decoded WITHOUT
/// signature validation — the gateway's AdminScheme enforces the signature on
/// every API call; this check only gates portal navigation. Cookie name mirrors
/// AuthCookieConstants.AdminAccessTokenCookieName and is kept in sync by hand
/// (the host does not compile-reference the AdminsManagement service assembly,
/// same as RequireAdminSignInMiddleware).
/// </summary>
internal static class AdminCookieClaimsReader
{
    internal const string AdminAccessTokenCookieName = ".DotNet.Application.Admin.SystemKey";

    internal static bool TryReadAdminClaims(string token, out IReadOnlyList<Claim> claims)
    {
        claims = [];
        var segments = token.Split('.');
        if (segments.Length != 3)
        {
            return false;
        }

        try
        {
            using var payload = JsonDocument.Parse(Base64Url.DecodeFromChars(segments[1]));
            var root = payload.RootElement;

            // Unauthenticated unless the token carries the admin marker claim
            // and has not expired (missing exp defers to the cookie's own
            // Expires attribute, which the browser enforces).
            if (!root.TryGetProperty("adminAccount", out var adminAccount)
                || !string.Equals(adminAccount.GetString(), "true", StringComparison.Ordinal))
            {
                return false;
            }

            if (root.TryGetProperty("exp", out var expires)
                && expires.TryGetInt64(out var epoch)
                && DateTimeOffset.FromUnixTimeSeconds(epoch) <= DateTimeOffset.UtcNow)
            {
                return false;
            }

            var decoded = new List<Claim>();
            foreach (var property in root.EnumerateObject())
            {
                if (property.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                {
                    decoded.Add(new Claim(property.Name, property.Value.ToString()));
                }
            }

            claims = decoded;
            return true;
        }
        // Malformed tokens (bad base64url / broken JSON) mean no session —
        // throwing here would crash the route render instead of bouncing the
        // admin to the sign-in page.
        catch (FormatException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

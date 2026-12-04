using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace Demo.Api.Auth;

/// <summary>
/// Maps Keycloak-specific token shapes to flat claims our policies can use:
/// "scope" (space-separated string)  -> one ec_scope claim per scope
/// "realm_access.roles" (nested JSON) -> one ec_role claim per role
/// "sub"                              -> ec_user_id
/// Policies depend on ec_* claims only, so swapping the IdP later only touches this class.
/// </summary>
public class KeycloakClaimsTransformation : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated)
        {
            return Task.FromResult(principal);
        }

        // TransformAsync can run more than once per request, so keep it idempotent.
        if (identity.HasClaim(c => c.Type == AuthClaims.UserId))
        {
            return Task.FromResult(principal);
        }

        var sub = identity.FindFirst("sub")?.Value;
        if (sub is not null)
        {
            identity.AddClaim(new Claim(AuthClaims.UserId, sub));
        }

        var scope = identity.FindFirst("scope")?.Value;
        if (!string.IsNullOrWhiteSpace(scope))
        {
            foreach (var s in scope.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                identity.AddClaim(new Claim(AuthClaims.Scope, s));
            }
        }

        var realmAccess = identity.FindFirst("realm_access")?.Value;
        if (!string.IsNullOrWhiteSpace(realmAccess))
        {
            using var doc = JsonDocument.Parse(realmAccess);
            if (doc.RootElement.TryGetProperty("roles", out var roles) && roles.ValueKind == JsonValueKind.Array)
            {
                foreach (var role in roles.EnumerateArray())
                {
                    var value = role.GetString();
                    if (!string.IsNullOrEmpty(value))
                    {
                        identity.AddClaim(new Claim(AuthClaims.Role, value));
                    }
                }
            }
        }

        return Task.FromResult(principal);
    }
}

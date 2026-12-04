using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

namespace Demo.Bff;

/// <summary>
/// Runs on every cookie validation. When the access token is about to expire it trades the
/// stored refresh token for new tokens at Keycloak, so the browser never notices.
/// </summary>
public static class TokenRefresher
{
    private static readonly TimeSpan RefreshWindow = TimeSpan.FromSeconds(30);

    public static async Task RefreshIfNeeded(CookieValidatePrincipalContext context)
    {
        var expiresAtText = context.Properties.GetTokenValue("expires_at");
        if (!DateTimeOffset.TryParse(expiresAtText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var expiresAt)
            || expiresAt - DateTimeOffset.UtcNow > RefreshWindow)
        {
            return;
        }

        var refreshToken = context.Properties.GetTokenValue("refresh_token");
        if (refreshToken is null)
        {
            context.RejectPrincipal();
            return;
        }

        var services = context.HttpContext.RequestServices;
        var oidc = services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);
        var metadata = await oidc.ConfigurationManager!.GetConfigurationAsync(context.HttpContext.RequestAborted);

        var response = await services.GetRequiredService<IHttpClientFactory>().CreateClient().PostAsync(
            metadata.TokenEndpoint,
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = oidc.ClientId!,
                ["client_secret"] = oidc.ClientSecret!,
                ["refresh_token"] = refreshToken
            }),
            context.HttpContext.RequestAborted);

        if (!response.IsSuccessStatusCode)
        {
            // Refresh token expired or revoked (e.g. SSO session ended): force a new login.
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(context.HttpContext.RequestAborted));
        var root = json.RootElement;

        context.Properties.UpdateTokenValue("access_token", root.GetProperty("access_token").GetString()!);
        context.Properties.UpdateTokenValue("refresh_token", root.GetProperty("refresh_token").GetString()!);
        context.Properties.UpdateTokenValue("expires_at",
            DateTimeOffset.UtcNow.AddSeconds(root.GetProperty("expires_in").GetInt32()).ToString("o", CultureInfo.InvariantCulture));

        context.ShouldRenew = true; // rewrite the cookie with the new tokens
    }
}

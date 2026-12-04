using Demo.Bff;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddTransforms(builderContext =>
    {
        // Swap the browser cookie for the session's access token before calling Demo.Api.
        builderContext.AddRequestTransform(async transformContext =>
        {
            var accessToken = await transformContext.HttpContext.GetTokenAsync("access_token");
            transformContext.ProxyRequest.Headers.Remove("Cookie");
            if (accessToken is not null)
            {
                transformContext.ProxyRequest.Headers.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
            }
        });
    });

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        options.Cookie.Name = "bff.session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // sandbox is plain HTTP, use Always in production

        options.Events.OnValidatePrincipal = TokenRefresher.RefreshIfNeeded;

        // API calls from the SPA must get 401, not a 302 to the login page.
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
    })
    .AddOpenIdConnect(options =>
    {
        options.Authority = builder.Configuration["Auth:Authority"];
        options.ClientId = builder.Configuration["Auth:ClientId"];
        options.ClientSecret = builder.Configuration["Auth:ClientSecret"]; // user-secrets, never appsettings
        options.RequireHttpsMetadata = false; // sandbox Keycloak is plain HTTP, keep true in production

        options.ResponseType = "code";
        options.ResponseMode = "query";       // Lax cookies survive the redirect back; form_post would need SameSite=None
        options.UsePkce = true;               // PKCE on top of the secret is still recommended
        options.SaveTokens = true;            // access/refresh/id tokens stay server-side in the auth cookie ticket
        options.MapInboundClaims = false;
        options.GetClaimsFromUserInfoEndpoint = false;

        options.Scope.Clear();
        foreach (var scope in builder.Configuration.GetSection("Auth:Scopes").Get<string[]>() ?? [])
        {
            options.Scope.Add(scope);
        }

        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.NonceCookie.SameSite = SameSiteMode.Lax;
        options.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

        // Login starts via the Angular proxy (localhost:4200), but Keycloak only knows the BFF's own callback.
        var redirectUri = builder.Configuration["Auth:RedirectUri"];
        options.Events.OnRedirectToIdentityProvider = context =>
        {
            context.ProtocolMessage.RedirectUri = redirectUri;
            return Task.CompletedTask;
        };

        // Same reason for logout: Keycloak must call back the BFF directly, which then sends the browser to the UI.
        var postLogoutRedirectUri = builder.Configuration["Auth:PostLogoutRedirectUri"];
        options.Events.OnRedirectToIdentityProviderForSignOut = context =>
        {
            context.ProtocolMessage.PostLogoutRedirectUri = postLogoutRedirectUri;
            return Task.CompletedTask;
        };
    });

// Authenticate with the cookie only, so an anonymous call is a 401 and never an OIDC redirect.
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("bff-api", policy => policy
        .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser());

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

// CSRF: the SameSite=Lax cookie plus a mandatory custom header. The Angular interceptor adds it;
// a forged cross-site request cannot set it without a CORS preflight, which this BFF never grants.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/bff/api")
        && context.Request.Headers["X-CSRF"] != "1")
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    await next();
});

app.MapControllers();
app.MapReverseProxy();

app.Run();

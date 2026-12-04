using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;

namespace Demo.Bff.Controllers
{
    [ApiController]
    [Route("bff")]
    public class AuthController(IConfiguration configuration) : ControllerBase
    {
        private string UiOrigin => configuration["Auth:UiOrigin"]!;

        // Browser navigates here (not XHR): 302 -> Keycloak -> /signin-oidc -> cookie set -> 302 back to the UI.
        [HttpGet("login")]
        public IActionResult Login([FromQuery] string? returnUrl)
        {
            return Challenge(
                new AuthenticationProperties { RedirectUri = SafeReturnUrl(returnUrl) },
                OpenIdConnectDefaults.AuthenticationScheme);
        }

        // Clears the BFF cookie, then ends the Keycloak session (uses the saved id_token as hint).
        [HttpGet("logout")]
        public IActionResult Logout()
        {
            return SignOut(
                new AuthenticationProperties { RedirectUri = UiOrigin },
                CookieAuthenticationDefaults.AuthenticationScheme,
                OpenIdConnectDefaults.AuthenticationScheme);
        }

        // SPA calls this on load: 200 + claims = logged in, 401 = show the login button.
        [HttpGet("user")]
        public IActionResult GetUser()
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Unauthorized();
            }

            var claims = User.Claims
                .Where(c => c.Type is "sub" or "name" or "preferred_username" or "email" or "realm_access")
                .Select(c => new { c.Type, c.Value });

            return Ok(claims);
        }

        // Only allow redirects back to the UI origin (open-redirect protection).
        private string SafeReturnUrl(string? returnUrl) =>
            returnUrl is not null && returnUrl.StartsWith(UiOrigin, StringComparison.OrdinalIgnoreCase)
                ? returnUrl
                : UiOrigin;
    }
}

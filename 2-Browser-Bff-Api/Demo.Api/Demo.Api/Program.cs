using Demo.Api.Auth;
using Demo.Api.Cases;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Auth:Authority"];
        options.Audience = builder.Configuration["Auth:Audience"];
        options.RequireHttpsMetadata = false; // sandbox Keycloak is plain HTTP, keep true in production
        options.MapInboundClaims = false;     // keep claim names exactly as in the token
    });

builder.Services.AddTransient<IClaimsTransformation, KeycloakClaimsTransformation>();
builder.Services.AddSingleton<IAuthorizationHandler, CaseOwnerHandler>();
builder.Services.AddSingleton<CaseStore>();

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.CaseRead, p => p.RequireClaim(AuthClaims.Scope, "case.read"))
    .AddPolicy(AuthPolicies.CaseWrite, p => p.RequireClaim(AuthClaims.Scope, "case.write"))
    .AddPolicy(AuthPolicies.CaseOwner, p => p.AddRequirements(new CaseOwnerRequirement()))
    .AddPolicy(AuthPolicies.AdminOnly, p => p.RequireClaim(AuthClaims.Role, "admin"));

// No CORS: the browser never calls this API, only Demo.Bff does (server to server).

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

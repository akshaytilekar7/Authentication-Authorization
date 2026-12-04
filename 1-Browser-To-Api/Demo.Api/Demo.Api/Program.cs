using Demo.Api.Auth;
using Demo.Api.Cases;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Demo.Api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.

            builder.Services.AddControllers();
            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddOpenApi();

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

            builder.Services.AddCors(options =>
            {
                options.AddDefaultPolicy(policy => policy
                    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
                    .AllowAnyHeader()
                    .AllowAnyMethod());
            });

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
            }

            // HTTPS redirection removed for the sandbox: the browser's CORS preflight (OPTIONS) cannot follow a redirect.
            // In production TLS is terminated at the gateway/load balancer.

            app.UseCors();

            app.UseAuthentication();
            app.UseAuthorization();


            app.MapControllers();

            app.Run();
        }
    }
}

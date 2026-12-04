using Microsoft.AspNetCore.Authorization;

namespace Demo.Api.Auth;

public sealed class CaseOwnerRequirement : IAuthorizationRequirement;

/// <summary>
/// Resource-based rule: a case may be accessed by its owner (token sub) or by an admin.
/// This cannot be a plain policy because it needs the loaded resource (the case) to compare against.
/// </summary>
public sealed class CaseOwnerHandler : AuthorizationHandler<CaseOwnerRequirement, Cases.CaseItem>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, CaseOwnerRequirement requirement, Cases.CaseItem resource)
    {
        var userId = context.User.FindFirst(AuthClaims.UserId)?.Value;
        var isAdmin = context.User.HasClaim(AuthClaims.Role, "admin");

        if (isAdmin || (userId is not null && userId == resource.OwnerId))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

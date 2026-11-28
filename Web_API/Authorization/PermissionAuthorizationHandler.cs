using Microsoft.AspNetCore.Authorization;

namespace Web_API.Authorization;

/// <summary>Checks Auth0 permissions or OAuth scopes for a policy requirement.</summary>
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (PlannerClaims.HasPermission(context.User, requirement.Permission))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}



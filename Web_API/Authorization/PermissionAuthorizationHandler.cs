using Microsoft.AspNetCore.Authorization;

namespace Web_API.Authorization;

/// <summary>Перевіряє, чи дозволи Auth0 або області дії OAuth задовольняють вимогу політики.</summary>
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



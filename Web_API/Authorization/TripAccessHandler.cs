using Kpz.Lab2.Data;
using Kpz.Lab2.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Web_API.Contracts;

namespace Web_API.Authorization;

public sealed class TripAccessHandler(KpzDbContext db)
    : AuthorizationHandler<TripAccessRequirement, Trip>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, TripAccessRequirement requirement, Trip trip)
    {
        var subject = PlannerClaims.GetSubject(context.User);
        if (context.User.Identity?.IsAuthenticated != true || subject is null)
            return;

        if (requirement.Operation == TripOperation.Read && trip.IsPublic)
        {
            context.Succeed(requirement);
            return;
        }

        var role = await db.TripMembers.AsNoTracking()
            .Where(member => member.TripId == trip.TripId && member.User.Auth0Subject == subject)
            .Select(member => new { member.Role, member.UserId })
            .SingleOrDefaultAsync();

        if (role is not null &&
            ((role.Role == TripMemberRoles.Owner && role.UserId == trip.OwnerId) ||
             (role.Role == TripMemberRoles.Participant && requirement.Operation != TripOperation.Manage) ||
             (role.Role == TripMemberRoles.Observer && requirement.Operation == TripOperation.Read)))
            context.Succeed(requirement);
    }
}

using System.Security.Claims;
using Kpz.Lab2.Data;
using Kpz.Lab2.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Web_API.Contracts;
using Route = Kpz.Lab2.Models.Route;

namespace Web_API.Authorization;

public sealed class PlannerAccess(KpzDbContext db, IAuthorizationService authorization)
{
    public Task<int?> UserIdAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var subject = PlannerClaims.GetSubject(user);
        return subject is null ? Task.FromResult<int?>(null) : db.Users.AsNoTracking()
            .Where(account => account.Auth0Subject == subject)
            .Select(account => (int?)account.UserId).SingleOrDefaultAsync(ct);
    }

    public async Task<bool> AllowsAsync(ClaimsPrincipal user, Trip trip, TripOperation operation) =>
        (await authorization.AuthorizeAsync(user, trip, [new TripAccessRequirement(operation)])).Succeeded;

    public async Task<Trip?> FindTripAsync(
        ClaimsPrincipal user, int tripId, TripOperation operation, CancellationToken ct)
    {
        var trip = await db.Trips.AsNoTracking().SingleOrDefaultAsync(x => x.TripId == tripId, ct);
        if (trip is null || !await AllowsAsync(user, trip, TripOperation.Read))
            return null;

        if (operation != TripOperation.Read && !await AllowsAsync(user, trip, operation))
            throw new PlannerAccessDeniedException();

        return trip;
    }

    public async Task<bool> AllowsRouteAsync(
        ClaimsPrincipal user, Route route, TripOperation operation, CancellationToken ct)
    {
        if (route.Trip is { } trip)
            return await AllowsAsync(user, trip, operation);

        if (operation == TripOperation.Read && route.IsShared)
            return PlannerClaims.GetSubject(user) is not null;

        return await UserIdAsync(user, ct) == route.OwnerId;
    }

    public static IQueryable<Trip> VisibleTrips(IQueryable<Trip> trips, int? userId) =>
        trips.Where(trip => trip.IsPublic || trip.Members.Any(member => member.UserId == userId &&
            (member.Role == TripMemberRoles.Observer || member.Role == TripMemberRoles.Participant || (member.Role == TripMemberRoles.Owner && member.UserId == trip.OwnerId))));
}

public sealed class PlannerAccessDeniedException : Exception;

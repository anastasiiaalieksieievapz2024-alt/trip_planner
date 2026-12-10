using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Kpz.Lab2.Data;
using Kpz.Lab2.Models;
using Microsoft.EntityFrameworkCore;
using Web_API.Authorization;
using Web_API.Contracts;
using Route = Kpz.Lab2.Models.Route;

namespace Web_API.Services;

public sealed class RouteService(KpzDbContext db, PlannerAccess access)
{
    public async Task<IReadOnlyList<RouteReadDto>> ListAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        if (PlannerClaims.GetSubject(user) is null)
            return [];

        var uid = await access.UserIdAsync(user, ct);
        var visibleTripIds = PlannerAccess.VisibleTrips(db.Trips, uid).Select(trip => trip.TripId);
        var routes = await WithPoints(db.Routes.AsNoTracking())
            .Where(route => (route.TripId == null && (route.IsShared || route.OwnerId == uid)) ||
                (route.TripId.HasValue && visibleTripIds.Contains(route.TripId.Value)))
            .OrderBy(route => route.Name).ThenBy(route => route.RouteId).ToListAsync(ct);
        return routes.Select(route => Map(route, user)).ToList();
    }

    public async Task<RouteReadDto?> GetAsync(ClaimsPrincipal user, int id, CancellationToken ct)
    {
        var route = await FindAsync(user, id, TripOperation.Read, ct);
        return route is null ? null : Map(route, user);
    }

    public async Task<RouteReadDto> CreateAsync(ClaimsPrincipal user, RouteWriteDto request, CancellationToken ct)
    {
        var uid = await access.UserIdAsync(user, ct) ?? throw new PlannerAccessDeniedException();
        if (!await ValidateAsync(request.Points, ct))
            throw new ValidationException("Invalid route point dates, order or type.");

        var route = new Route { OwnerId = uid, Name = request.Name.Trim(), Description = request.Description?.Trim() };
        ApplyPoints(route, request.Points ?? []);
        db.Routes.Add(route);
        await db.SaveChangesAsync(ct);
        return Map(route, user);
    }

    public async Task<RouteReadDto?> CopyAsync(ClaimsPrincipal user, int id, CancellationToken ct)
    {
        var source = await FindAsync(user, id, TripOperation.Read, ct);
        if (source is null)
            return null;

        var ownerId = await access.UserIdAsync(user, ct) ?? throw new PlannerAccessDeniedException();
        var copy = new Route { OwnerId = ownerId, Name = source.Name, Description = source.Description };
        foreach (var point in Map(source, user).Points)
        {
            copy.Points.Add(new RoutePoint
            {
                Sequence = point.Sequence, ItineraryItemTypeId = point.ItineraryItemTypeId,
                Title = point.Title, Description = point.Description, StartDateTime = point.StartDateTime,
                EndDateTime = point.EndDateTime, Address = point.Address,
                Latitude = point.Latitude, Longitude = point.Longitude
            });
        }

        db.Routes.Add(copy);
        await db.SaveChangesAsync(ct);
        return Map(copy, user);
    }

    public async Task<RouteReadDto?> UpdateAsync(ClaimsPrincipal user, int id, RouteWriteDto request, CancellationToken ct)
    {
        var route = await FindAsync(user, id, TripOperation.Collaborate, ct);
        if (route is null)
            return null;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (request.Points is not null)
        {
            if (route.TripId is not null)
                throw new ValidationException("Use the trip itinerary endpoints to change its points.");

            if (!await ValidateAsync(request.Points, ct))
                throw new ValidationException("Invalid route point dates, order or type.");

            // Зіставляємо точки за порядковим номером, щоб зберегти їхні ідентифікатори й коментарі.
            var pointsBySequence = route.Points.ToDictionary(point => point.Sequence);
            var incomingSequences = request.Points.Select(point => point.Sequence).ToHashSet();
            var removed = route.Points.Where(point => !incomingSequences.Contains(point.Sequence)).ToList();
            await DeletePointCommentsAsync(removed.Select(point => point.RoutePointId).ToArray(), ct);
            foreach (var point in removed)
            {
                db.RoutePoints.Remove(point);
                route.Points.Remove(point);
            }

            foreach (var point in request.Points)
            {
                if (!pointsBySequence.TryGetValue(point.Sequence, out var existing))
                {
                    existing = new RoutePoint { Sequence = point.Sequence, Title = string.Empty };
                    route.Points.Add(existing);
                }
                ApplyPoint(existing, point);
            }
        }

        route.Name = request.Name.Trim();
        route.Description = request.Description?.Trim();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Map(route, user);
    }

    public async Task<bool> DeleteAsync(ClaimsPrincipal user, int id, CancellationToken ct)
    {
        var route = await FindAsync(user, id, TripOperation.Manage, ct);
        if (route is null)
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Trips.Where(trip => trip.SourceRouteId == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(trip => trip.SourceRouteId, (int?)null), ct);
        await DeletePointCommentsAsync(route.Points.Select(point => point.RoutePointId).ToArray(), ct);
        db.Routes.Remove(route);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<ShareRouteResult?> ShareAsync(ClaimsPrincipal user, int id, bool? makeShared, CancellationToken ct)
    {
        var route = await FindAsync(user, id, TripOperation.Read, ct);
        if (route is null)
            return null;

        if (makeShared.HasValue)
        {
            if (route.TripId is not null)
                throw new ValidationException("Change trip visibility through the trip endpoint.");

            if (!await access.AllowsRouteAsync(user, route, TripOperation.Manage, ct))
                throw new PlannerAccessDeniedException();

            route.IsShared = makeShared.Value;
            await db.SaveChangesAsync(ct);
        }

        return new ShareRouteResult(route.RouteId, route.Trip?.IsPublic ?? route.IsShared);
    }

    private async Task DeletePointCommentsAsync(int[] pointIds, CancellationToken ct)
    {
        if (pointIds.Length != 0)
            await db.ItineraryItemComments.Where(comment => comment.RoutePointId.HasValue &&
                pointIds.Contains(comment.RoutePointId.Value)).ExecuteDeleteAsync(ct);
    }

    private async Task<Route?> FindAsync(
        ClaimsPrincipal user, int id, TripOperation operation, CancellationToken ct)
    {
        var route = await WithPoints(db.Routes).SingleOrDefaultAsync(x => x.RouteId == id, ct);
        if (route is null || !await access.AllowsRouteAsync(user, route, TripOperation.Read, ct))
            return null;
        if (operation != TripOperation.Read && !await access.AllowsRouteAsync(user, route, operation, ct))
            throw new PlannerAccessDeniedException();

        return route;
    }

    private async Task<bool> ValidateAsync(IReadOnlyList<RoutePointWriteDto>? points, CancellationToken ct)
    {
        if (points is null || points.Count == 0)
            return true;

        if (points.Any(point => point is null || point.StartDateTime == default || point.EndDateTime < point.StartDateTime) ||
            points.Select(point => point.Sequence).Distinct().Count() != points.Count)
            return false;

        var typeIds = points.Select(point => point.ItineraryItemTypeId).Distinct().ToArray();
        return await db.ItineraryItemTypes.CountAsync(type => typeIds.Contains(type.ItineraryItemTypeId), ct) == typeIds.Length;
    }

    private static void ApplyPoints(Route route, IEnumerable<RoutePointWriteDto> points)
    {
        foreach (var point in points)
        {
            var entity = new RoutePoint { Sequence = point.Sequence, Title = string.Empty };
            ApplyPoint(entity, point);
            route.Points.Add(entity);
        }
    }

    private static void ApplyPoint(RoutePoint entity, RoutePointWriteDto point)
    {
        entity.ItineraryItemTypeId = point.ItineraryItemTypeId;
        entity.Title = point.Title.Trim();
        entity.Description = point.Description?.Trim();
        entity.StartDateTime = point.StartDateTime;
        entity.EndDateTime = point.EndDateTime;
        entity.Address = point.Address?.Trim();
        entity.Latitude = point.Latitude;
        entity.Longitude = point.Longitude;
    }

    private static IQueryable<Route> WithPoints(IQueryable<Route> routes) => routes.AsSplitQuery()
        .Include(route => route.Points).Include(route => route.Trip).ThenInclude(trip => trip!.ItineraryItems);

    private static RouteReadDto Map(Route route, ClaimsPrincipal user)
    {
        var points = route.Trip is { } trip
            ? trip.ItineraryItems.OrderBy(item => item.RouteSequence.HasValue ? 0 : 1)
                .ThenBy(item => item.RouteSequence).ThenBy(item => item.StartDateTime).ThenBy(item => item.ItemId)
                .Select((item, index) => new RoutePointReadDto(item.ItemId, index, item.ItineraryItemTypeId,
                    item.Title, item.Description, item.StartDateTime, item.EndDateTime, item.Address, item.Latitude, item.Longitude))
            : route.Points.OrderBy(point => point.Sequence)
                .Select(point => new RoutePointReadDto(point.RoutePointId, point.Sequence, point.ItineraryItemTypeId,
                    point.Title, point.Description, point.StartDateTime, point.EndDateTime, point.Address, point.Latitude, point.Longitude));

        return new RouteReadDto(route.RouteId, route.OwnerId, route.Name, route.Description,
            route.Trip?.IsPublic ?? route.IsShared, route.CreatedAt,
            PlannerClaims.HasPermission(user, AuthorizationPolicies.ReadItineraryPermission) ? points.ToList() : [], route.TripId);
    }
}

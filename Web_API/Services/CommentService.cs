using System.Linq.Expressions;
using System.Security.Claims;
using Kpz.Lab2.Data;
using Kpz.Lab2.Models;
using Microsoft.EntityFrameworkCore;
using Web_API.Authorization;
using Web_API.Contracts;
using Route = Kpz.Lab2.Models.Route;

namespace Web_API.Services;

public sealed class CommentService(KpzDbContext db, PlannerAccess access, ITripCommentService tripComments)
{
    private static readonly Expression<Func<RouteComment, RouteCommentReadDto>> RouteProjection =
        comment => new RouteCommentReadDto(comment.RouteCommentId, comment.Route.TripId, comment.RouteId,
            comment.UserId, comment.User.FullName, comment.Content, comment.CreatedAt, comment.UpdatedAt);

    private static readonly Expression<Func<ItineraryItemComment, ItineraryItemCommentReadDto>> PointProjection =
        comment => new ItineraryItemCommentReadDto(comment.ItineraryItemCommentId,
            comment.ItineraryItem == null ? null : comment.ItineraryItem.TripId,
            comment.RoutePoint != null ? comment.RoutePoint.RouteId :
                comment.ItineraryItem!.Trip.Route == null ? null : comment.ItineraryItem.Trip.Route.RouteId,
            comment.ItineraryItemId, comment.UserId, comment.User.FullName, comment.Content, comment.CreatedAt,
            comment.UpdatedAt, comment.RoutePointId);

    public async Task<IReadOnlyList<RouteCommentReadDto>?> GetRouteCommentsAsync(
        ClaimsPrincipal user, int routeId, CancellationToken ct)
    {
        if (await ReadableRouteAsync(user, routeId, ct) is null)
            return null;

        return await db.RouteComments.AsNoTracking().Where(x => x.RouteId == routeId)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.RouteCommentId).Select(RouteProjection).ToListAsync(ct);
    }

    public async Task<RouteCommentReadDto?> AddRouteCommentAsync(
        ClaimsPrincipal user, int routeId, string content, CancellationToken ct)
    {
        if (await ReadableRouteAsync(user, routeId, ct) is null)
            return null;

        var comment = new RouteComment
        {
            RouteId = routeId,
            UserId = await RequireAuthorAsync(user, ct),
            Content = content.Trim()
        };
        db.RouteComments.Add(comment);
        await db.SaveChangesAsync(ct);
        return await db.RouteComments.AsNoTracking().Where(x => x.RouteCommentId == comment.RouteCommentId)
            .Select(RouteProjection).SingleAsync(ct);
    }

    public async Task<IReadOnlyList<ItineraryItemCommentReadDto>?> GetItemCommentsAsync(
        ClaimsPrincipal user, int tripId, int itemId, CancellationToken ct)
    {
        if (!await CanReadItemAsync(user, tripId, itemId, ct))
            return null;

        return await ListPointsAsync(db.ItineraryItemComments.Where(x => x.ItineraryItemId == itemId), ct);
    }

    public async Task<ItineraryItemCommentReadDto?> AddItemCommentAsync(
        ClaimsPrincipal user, int tripId, int itemId, string content, CancellationToken ct) =>
        await CanReadItemAsync(user, tripId, itemId, ct)
            ? await AddPointAsync(user, itemId, null, content, ct) : null;

    public async Task<IReadOnlyList<ItineraryItemCommentReadDto>?> GetTemplatePointCommentsAsync(
        ClaimsPrincipal user, int routeId, int pointId, CancellationToken ct) =>
        await CanReadTemplatePointAsync(user, routeId, pointId, ct)
            ? await ListPointsAsync(db.ItineraryItemComments.Where(x => x.RoutePointId == pointId), ct) : null;

    public async Task<ItineraryItemCommentReadDto?> AddTemplatePointCommentAsync(
        ClaimsPrincipal user, int routeId, int pointId, string content, CancellationToken ct) =>
        await CanReadTemplatePointAsync(user, routeId, pointId, ct)
            ? await AddPointAsync(user, null, pointId, content, ct) : null;

    public async Task<bool> MutateAsync(ClaimsPrincipal user, string commentId, string? content, CancellationToken ct)
    {
        var separator = commentId.IndexOf('-');
        var target = separator < 0 ? "trip" : commentId[..separator];
        if (!int.TryParse(commentId.AsSpan(separator + 1), out var id) || id <= 0)
            return false;

        switch (target)
        {
            case "trip":
                var tripId = await db.TripComments.AsNoTracking().Where(x => x.TripCommentId == id)
                    .Select(x => (int?)x.TripId).SingleOrDefaultAsync(ct);
                return tripId.HasValue && (content is null
                    ? await tripComments.DeleteCommentAsync(user, tripId.Value, id, ct)
                    : await tripComments.UpdateCommentAsync(user, tripId.Value, id, content, ct) is not null);
            case "route":
                var routeComment = await db.RouteComments.Include(x => x.Route.Trip)
                    .SingleOrDefaultAsync(x => x.RouteCommentId == id, ct);
                if (routeComment is null || !await access.AllowsRouteAsync(user, routeComment.Route, TripOperation.Read, ct))
                    return false;
                await RequireAuthorOrOwnerAsync(user, routeComment.UserId, routeComment.Route.Trip, ct);
                if (content is null)
                    db.RouteComments.Remove(routeComment);
                else
                {
                    routeComment.Content = content.Trim();
                    routeComment.UpdatedAt = DateTime.UtcNow;
                }
                break;
            case "item":
                var pointComment = await db.ItineraryItemComments.Include(x => x.ItineraryItem!.Trip)
                    .Include(x => x.RoutePoint!.Route).SingleOrDefaultAsync(x => x.ItineraryItemCommentId == id, ct);
                if (pointComment is null)
                    return false;
                var trip = pointComment.ItineraryItem?.Trip;
                var readable = trip is not null
                    ? await access.AllowsAsync(user, trip, TripOperation.Read)
                    : await access.AllowsRouteAsync(user, pointComment.RoutePoint!.Route, TripOperation.Read, ct);
                if (!readable)
                    return false;
                await RequireAuthorOrOwnerAsync(user, pointComment.UserId, trip, ct);
                if (content is null)
                    db.ItineraryItemComments.Remove(pointComment);
                else
                {
                    pointComment.Content = content.Trim();
                    pointComment.UpdatedAt = DateTime.UtcNow;
                }
                break;
            default:
                return false;
        }

        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<ItineraryItemCommentReadDto> AddPointAsync(
        ClaimsPrincipal user, int? itemId, int? pointId, string content, CancellationToken ct)
    {
        var comment = new ItineraryItemComment
        {
            ItineraryItemId = itemId,
            RoutePointId = pointId,
            UserId = await RequireAuthorAsync(user, ct),
            Content = content.Trim()
        };
        db.ItineraryItemComments.Add(comment);
        await db.SaveChangesAsync(ct);
        return await db.ItineraryItemComments.AsNoTracking()
            .Where(x => x.ItineraryItemCommentId == comment.ItineraryItemCommentId)
            .Select(PointProjection).SingleAsync(ct);
    }

    private static async Task<IReadOnlyList<ItineraryItemCommentReadDto>> ListPointsAsync(
        IQueryable<ItineraryItemComment> query, CancellationToken ct) =>
        await query.AsNoTracking().OrderBy(x => x.CreatedAt).ThenBy(x => x.ItineraryItemCommentId)
            .Select(PointProjection).ToListAsync(ct);

    private async Task<Route?> ReadableRouteAsync(ClaimsPrincipal user, int routeId, CancellationToken ct)
    {
        var route = await db.Routes.AsNoTracking().Include(x => x.Trip)
            .SingleOrDefaultAsync(x => x.RouteId == routeId, ct);
        return route is not null && await access.AllowsRouteAsync(user, route, TripOperation.Read, ct) ? route : null;
    }

    private async Task<bool> CanReadItemAsync(ClaimsPrincipal user, int tripId, int itemId, CancellationToken ct) =>
        await access.FindTripAsync(user, tripId, TripOperation.Read, ct) is not null &&
        await db.ItineraryItems.AnyAsync(x => x.TripId == tripId && x.ItemId == itemId, ct);

    private async Task<bool> CanReadTemplatePointAsync(ClaimsPrincipal user, int routeId, int pointId, CancellationToken ct) =>
        await ReadableRouteAsync(user, routeId, ct) is { TripId: null } &&
        await db.RoutePoints.AnyAsync(x => x.RouteId == routeId && x.RoutePointId == pointId, ct);

    private async Task<int> RequireAuthorAsync(ClaimsPrincipal user, CancellationToken ct) =>
        await access.UserIdAsync(user, ct) ?? throw new PlannerAccessDeniedException();

    private async Task RequireAuthorOrOwnerAsync(ClaimsPrincipal user, int authorId, Trip? trip, CancellationToken ct)
    {
        if (await access.UserIdAsync(user, ct) != authorId &&
            (trip is null || !await access.AllowsAsync(user, trip, TripOperation.Manage)))
            throw new PlannerAccessDeniedException();
    }
}

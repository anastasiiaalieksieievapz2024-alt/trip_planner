using System.Security.Claims;
using Kpz.Lab2.Data;
using Kpz.Lab2.Models;
using Web_API.Authorization;
using Web_API.Contracts;
using Microsoft.EntityFrameworkCore;
using Web_API.Mappings;

namespace Web_API.Services;

/// <summary>Реалізує бізнес-правила читання, авторизації та створення поїздок.</summary>
public sealed class TripService(KpzDbContext db, PlannerAccess access) : ITripService
{
    public async Task<IReadOnlyList<TripCategoryReadDto>> GetCategoriesAsync(CancellationToken cancellationToken) =>
        await db.TripCategories.AsNoTracking()
            .OrderBy(category => category.Name).ThenBy(category => category.TripCategoryId)
            .Select(category => new TripCategoryReadDto(category.TripCategoryId, category.Name))
            .ToListAsync(cancellationToken);

    public async Task<PagedResult<TripReadDto>> GetTripsAsync(
        ClaimsPrincipal user,
        TripCollectionQuery query,
        CancellationToken cancellationToken)
    {
        var userId = await access.UserIdAsync(user, cancellationToken);
        var trips = PlannerAccess.VisibleTrips(db.Trips.AsNoTracking(), userId);

        if (!string.IsNullOrWhiteSpace(query.Destination))
            trips = trips.Where(trip => trip.Destination.Contains(query.Destination));
        if (!string.IsNullOrWhiteSpace(query.Search))
            trips = trips.Where(trip => trip.TripName.Contains(query.Search) || trip.Destination.Contains(query.Search));
        if (!string.IsNullOrWhiteSpace(query.Status))
            trips = trips.Where(trip => (trip.Status ?? "planned") == query.Status);
        if (!string.IsNullOrWhiteSpace(query.TravelType))
            trips = trips.Where(trip => (trip.TravelType ?? (trip.Members.Count > 1 ? "group" : "solo")) == query.TravelType);
        if (!string.IsNullOrWhiteSpace(query.Category))
            trips = trips.Where(trip => trip.Category.Name.Contains(query.Category));

        var totalCount = await trips.CountAsync(cancellationToken);
        var descending = query.SortOrder == "desc";
        var orderedTrips = query.SortBy.ToLowerInvariant() switch
        {
            "tripname" => descending ? trips.OrderByDescending(trip => trip.TripName) : trips.OrderBy(trip => trip.TripName),
            "destination" => descending ? trips.OrderByDescending(trip => trip.Destination) : trips.OrderBy(trip => trip.Destination),
            "enddate" => descending ? trips.OrderByDescending(trip => trip.EndDate) : trips.OrderBy(trip => trip.EndDate),
            "category" => descending ? trips.OrderByDescending(trip => trip.Category.Name) : trips.OrderBy(trip => trip.Category.Name),
            _ => descending ? trips.OrderByDescending(trip => trip.StartDate) : trips.OrderBy(trip => trip.StartDate)
        };

        var items = await orderedTrips.ThenBy(trip => trip.TripId)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(trip => new TripReadDto(
                trip.TripId,
                trip.TripName,
                trip.Destination,
                trip.StartDate,
                trip.EndDate,
                trip.Description,
                trip.TripCategoryId,
                trip.Category.Name,
                trip.Route == null ? null : trip.Route.RouteId, trip.SourceRouteId, trip.IsPublic,
                trip.OwnerId == userId, null, trip.CoverUrl, trip.TravelType, trip.Status,
                trip.Members.Where(member => trip.Members.Any(current => current.UserId == userId))
                    .OrderBy(member => member.UserId).Select(member => member.User.FullName).ToList()))
            .ToListAsync(cancellationToken);
        var totalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize);
        return new PagedResult<TripReadDto>(items, query.Page, query.PageSize, totalCount, totalPages);
    }

    public async Task<TripReadDto?> GetTripAsync(
        ClaimsPrincipal user,
        int tripId,
        CancellationToken cancellationToken)
    {
        var visibleTrip = await access.FindTripAsync(user, tripId, TripOperation.Read, cancellationToken);
        if (visibleTrip is null)
            return null;

        var canManage = await access.AllowsAsync(user, visibleTrip, TripOperation.Manage);
        var canCollaborate = canManage || await access.AllowsAsync(user, visibleTrip, TripOperation.Collaborate);
        return await db.Trips.AsNoTracking().Where(trip => trip.TripId == tripId)
            .Select(trip => new TripReadDto(
                trip.TripId,
                trip.TripName,
                trip.Destination,
                trip.StartDate,
                trip.EndDate,
                trip.Description,
                trip.TripCategoryId,
                trip.Category.Name,
                trip.Route == null ? null : trip.Route.RouteId, trip.SourceRouteId, trip.IsPublic,
                canManage, canManage ? trip.PlanningNotes : null, trip.CoverUrl, trip.TravelType, trip.Status,
                trip.Members.Where(member => canCollaborate).OrderBy(member => member.UserId)
                    .Select(member => member.User.FullName).ToList(), canCollaborate))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<TripCreationResult> CreateTripAsync(
        ClaimsPrincipal user,
        CreateTripDto request,
        CancellationToken cancellationToken)
    {
        var userId = await access.UserIdAsync(user, cancellationToken);
        if (userId is null)
        {
            return new TripCreationResult(TripCreationStatus.PlannerAccountNotFound, null);
        }

        var categoryExists = await db.TripCategories.AsNoTracking()
            .AnyAsync(category => category.TripCategoryId == request.TripCategoryId, cancellationToken);
        if (!categoryExists)
        {
            return new TripCreationResult(TripCreationStatus.CategoryNotFound, null);
        }

        var route = request.RouteId == 0 ? null : await db.Routes.AsNoTracking().Include(candidate => candidate.Points)
            .SingleOrDefaultAsync(candidate => candidate.RouteId == request.RouteId &&
                candidate.TripId == null && (candidate.IsShared || candidate.OwnerId == userId.Value), cancellationToken);
        if (route is null && request.RouteId != 0)
            return new TripCreationResult(TripCreationStatus.RouteNotFound, null);
        if (route?.Points.Any(point => DateOnly.FromDateTime(point.StartDateTime) < request.StartDate ||
            DateOnly.FromDateTime(point.EndDateTime) > request.EndDate) == true)
            return new TripCreationResult(TripCreationStatus.RouteOutsideTripDates, null);

        var trip = new Trip { OwnerId = userId.Value, SourceRouteId = route?.RouteId,
            TripName = string.Empty, Destination = string.Empty };
        DomainDtoMapper.Apply(request, trip);

        db.Trips.Add(trip);
        trip.Members.Add(new TripMember { UserId = userId.Value, Role = TripMemberRoles.Owner });
        foreach (var point in (route?.Points ?? []).OrderBy(point => point.Sequence))
            trip.ItineraryItems.Add(new ItineraryItem
            {
                ItineraryItemTypeId = point.ItineraryItemTypeId,
                RouteSequence = point.Sequence,
                Title = point.Title,
                Description = point.Description,
                StartDateTime = point.StartDateTime,
                EndDateTime = point.EndDateTime,
                Address = point.Address,
                Latitude = point.Latitude,
                Longitude = point.Longitude
            });

        trip.Route = new Kpz.Lab2.Models.Route
        {
            OwnerId = userId.Value,
            Name = route?.Name ?? trip.TripName,
            Description = route?.Description
        };
        await db.SaveChangesAsync(cancellationToken);

        await db.Entry(trip).Reference(candidate => candidate.Category).LoadAsync(cancellationToken);
        var response = DomainDtoMapper.ToReadDto(trip, canManage: true);
        return new TripCreationResult(TripCreationStatus.Created, response);
    }

    public async Task<TripMutationResult> UpdateTripAsync(
        ClaimsPrincipal user,
        int tripId,
        UpdateTripDto request,
        CancellationToken cancellationToken)
    {
        if (await access.FindTripAsync(user, tripId, TripOperation.Manage, cancellationToken) is null)
            return new TripMutationResult(TripMutationStatus.TripNotFound, null);

        var trip = await db.Trips.Include(x => x.Route).SingleAsync(x => x.TripId == tripId, cancellationToken);
        if (await db.ItineraryItems.AnyAsync(item => item.TripId == tripId &&
            (DateOnly.FromDateTime(item.StartDateTime) < request.StartDate ||
             DateOnly.FromDateTime(item.EndDateTime) > request.EndDate), cancellationToken))
            return new TripMutationResult(TripMutationStatus.ItineraryOutsideTripDates, null);

        var categoryExists = await db.TripCategories.AsNoTracking()
            .AnyAsync(category => category.TripCategoryId == request.TripCategoryId, cancellationToken);
        if (!categoryExists)
        {
            return new TripMutationResult(TripMutationStatus.CategoryNotFound, null);
        }

        DomainDtoMapper.Apply(request, trip);
        await db.SaveChangesAsync(cancellationToken);
        await db.Entry(trip).Reference(candidate => candidate.Category).LoadAsync(cancellationToken);

        return new TripMutationResult(TripMutationStatus.Updated, DomainDtoMapper.ToReadDto(trip, canManage: true));
    }

    public async Task<bool> DeleteTripAsync(
        ClaimsPrincipal user,
        int tripId,
        CancellationToken cancellationToken)
    {
        if (await access.FindTripAsync(user, tripId, TripOperation.Manage, cancellationToken) is null)
            return false;

        var trip = await db.Trips.SingleAsync(x => x.TripId == tripId, cancellationToken);
        db.Trips.Remove(trip);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}

using Web_API.Contracts;

namespace Web_API.Services;

public enum TripCreationStatus
{
    Created,
    PlannerAccountNotFound,
    CategoryNotFound,
    RouteOutsideTripDates,
    RouteNotFound
}

public sealed record TripCreationResult(TripCreationStatus Status, TripReadDto? Trip);

public enum TripMutationStatus
{
    Updated,
    PlannerAccountNotFound,
    TripNotFound,
    ItineraryOutsideTripDates,
    CategoryNotFound
}

public sealed record TripMutationResult(TripMutationStatus Status, TripReadDto? Trip);



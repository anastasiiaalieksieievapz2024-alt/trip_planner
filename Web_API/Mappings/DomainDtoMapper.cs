using Kpz.Lab2.Models;
using Web_API.Contracts;

namespace Web_API.Mappings;

/// <summary>Ручний мапінг між EF доменними сутностями та API DTO.</summary>
public static class DomainDtoMapper
{
    public static TripReadDto ToReadDto(Trip trip, bool canManage) => new(
        trip.TripId, trip.TripName, trip.Destination, trip.StartDate, trip.EndDate,
        trip.Description, trip.TripCategoryId, trip.Category.Name,
        trip.Route?.RouteId, trip.SourceRouteId, trip.IsPublic,
        canManage, canManage ? trip.PlanningNotes : null, trip.CoverUrl, trip.TravelType, trip.Status);

    public static void Apply(TripWriteDto source, Trip target)
    {
        target.TripCategoryId = source.TripCategoryId;
        target.TripName = source.TripName;
        target.Destination = source.Destination;
        target.StartDate = source.StartDate;
        target.EndDate = source.EndDate;
        target.Description = source.Description;
        target.PlanningNotes = source.PlanningNotes;
        target.IsPublic = source.IsPublic ?? target.IsPublic;
        if (source.CoverUrl is not null) target.CoverUrl = string.IsNullOrWhiteSpace(source.CoverUrl) ? null : source.CoverUrl.Trim();
        target.TravelType = source.TravelType ?? target.TravelType;
        target.Status = source.Status ?? target.Status;
    }

    public static ItineraryItemReadDto ToReadDto(
        ItineraryItem item, string type, IReadOnlyList<BookingConfirmation> bookings) => new(
        item.ItemId, type, item.Title, item.Description, item.StartDateTime,
        item.EndDateTime, item.Address, item.Latitude, item.Longitude, bookings, item.Notes, item.TransportMode, item.ItineraryItemTypeId);

    public static ItineraryItem ToEntity(CreateItineraryItemDto source, int tripId) => new()
    {
        TripId = tripId,
        ItineraryItemTypeId = source.ItineraryItemTypeId,
        Title = source.Title,
        Description = source.Description,
        StartDateTime = source.StartDateTime,
        EndDateTime = source.EndDateTime,
        Address = source.Address,
        Latitude = source.Latitude,
        Longitude = source.Longitude,
        Notes = source.Notes,
        TransportMode = source.TransportMode
    };

    public static void Apply(UpdateItineraryItemDto source, ItineraryItem target)
    {
        target.ItineraryItemTypeId = source.ItineraryItemTypeId;
        target.Title = source.Title;
        target.Description = source.Description;
        target.StartDateTime = source.StartDateTime;
        target.EndDateTime = source.EndDateTime;
        target.Address = source.Address;
        target.Latitude = source.Latitude;
        target.Longitude = source.Longitude;
        target.Notes = source.Notes ?? target.Notes;
        target.TransportMode = source.TransportMode ?? target.TransportMode;
    }

    public static TripMemberReadDto ToReadDto(TripMember member) => new(
        member.UserId, member.User.FullName, member.User.Email, member.Role, member.JoinedAt);
}



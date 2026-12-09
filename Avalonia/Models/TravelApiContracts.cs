using System;
using System.Collections.Generic;

namespace TripPlanner.Avalonia.Models;

internal sealed record ApiPage<T>(IReadOnlyList<T> Items, int TotalPages);
internal sealed record ApiAccount(int? PlannerUserId, string? UserId = null);
internal sealed record ApiRoute(int RouteId, int OwnerId, string Name, string? Description, bool IsShared,
    IReadOnlyList<ApiPoint> Points, int? TripId);
internal sealed record ApiPoint(int ItineraryItemTypeId, int Sequence, string Title, string? Description,
    DateTime StartDateTime, DateTime EndDateTime, string? Address, decimal? Latitude, decimal? Longitude, int RoutePointId = 0);
internal sealed record ApiRouteUpdate(string Name, string? Description, IReadOnlyList<ApiPoint>? Points = null);
internal sealed record ApiTrip(int TripId, string TripName, string Destination, DateOnly StartDate, DateOnly EndDate,
    string? Description, int? RouteId, string? CoverUrl, int TripCategoryId, bool CanManage, bool CanCollaborate,
    bool IsPublic, string? PlanningNotes, string? TravelType, string? Status,
    string? Category = null, IReadOnlyList<string>? MemberNames = null);
internal sealed record ApiEvent(string Title, DateTime StartDateTime, string? Address, decimal? Latitude, decimal? Longitude,
    int ItemId, DateTime EndDateTime, string? Description, string? Notes, string? TransportMode,
    int? ItineraryItemTypeId, IReadOnlyList<ApiBooking>? Bookings, string? Type);
internal sealed record ApiTripCategory(int TripCategoryId, string Name);
internal sealed record ApiMember(int UserId, string FullName, string Email, string Role);
internal sealed record ApiComment(string CommentId, int UserId, string Author, string Content, DateTime CreatedAt, DateTime? UpdatedAt);
internal sealed record ApiDocument(int Id, string Name, string Category, bool Required, bool Ready, DateOnly? ExpiresOn, string? FileName);
internal sealed record ApiBooking(int BookingId, string BookingNumber, string Provider, string Status,
    decimal Price, string? Currency, string? ConfirmationDetails, string? FileName);
internal sealed record ApiBookingWrite(int? BookingId, string BookingNumber, string Provider, string Status,
    decimal Price, string Currency, string? ConfirmationDetails, string? FileName, byte[]? FileContent, bool RemoveFile);
internal sealed record ApiEventWrite(int ItineraryItemTypeId, string Title, string? Description,
    DateTime StartDateTime, DateTime EndDateTime, string? Address, decimal? Latitude, decimal? Longitude,
    string? Notes, string? TransportMode, ApiBookingWrite? Booking = null);
internal sealed record ApiTripWrite(string TripName, string Destination, DateOnly StartDate, DateOnly EndDate,
    string? Description, string? PlanningNotes, int TripCategoryId, bool IsPublic, string? CoverUrl, string TravelType,
    string Status, int RouteId = 0, bool StartEmpty = false);

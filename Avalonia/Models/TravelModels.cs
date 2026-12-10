using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace TripPlanner.Avalonia.Models;

public interface IMapLocation
{
    string MapTitle { get; }
    string? MapDetails => null;
    decimal? Latitude { get; }
    decimal? Longitude { get; }
    string? TransportMode => null;
}

public sealed class RoutePoint(string name, string address, decimal? latitude = null, decimal? longitude = null) : IMapLocation
{
    public string Name { get; } = name;

    public string Address { get; } = address;
    public string MapTitle => Name;
    public string? MapDetails => Address;
    public decimal? Latitude { get; } = latitude;
    public decimal? Longitude { get; } = longitude;

    internal ApiPoint? ApiData { get; init; }
}

public sealed record TravelRoute(string Name, string Description, ObservableCollection<RoutePoint> Points)
{
    public int Id { get; init; }
    public int? TripId { get; init; }
    public bool OwnsRoute { get; init; }
    public bool IsPersonalRoute => OwnsRoute && !IsShared && TripId is null;
    public bool CanEditDetails { get; init; }
    public bool IsShared { get; init; }
    public bool CanEditPoints { get; init; } = true;
    public string Visibility { get; init; } = "Демонстраційний";
}

public sealed record TripEvent(string Title, DateTime StartsAt, string Location,
    decimal? Latitude = null, decimal? Longitude = null) : IMapLocation
{
    public string MapTitle => Title;
    public string? MapDetails => Location;
    public string? TransportMode => !string.IsNullOrWhiteSpace(ApiData?.TransportMode) ? ApiData.TransportMode
        : ApiData?.Type == "Flight" ? "flight" : null;
    public bool HasCoordinates => Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180;
    public string CategoryLabel => ApiData?.ItineraryItemTypeId switch
    {
        1 => "Транспорт", 2 => "Проживання", 3 => "Трансфер", 5 => "Ресторан", _ => "Активність",
    };
    public string CategoryGlyph => ApiData?.ItineraryItemTypeId switch
    {
        1 => "✈", 2 => "▰", 3 => "▣", 5 => "♨", _ => "◇",
    };
    public bool IsTransport => ApiData?.ItineraryItemTypeId == 1;
    public bool IsAccommodation => ApiData?.ItineraryItemTypeId == 2;
    public bool IsTransfer => ApiData?.ItineraryItemTypeId == 3;
    public bool IsMeal => ApiData?.ItineraryItemTypeId == 5;
    public string LocationLabel => $"{CategoryLabel} · {Location}";
    public string TimeRange => ApiData is { } item
        ? $"{StartsAt:HH:mm} – {item.EndDateTime:HH:mm} · {Duration(item.EndDateTime - StartsAt)}"
        : $"{StartsAt:HH:mm}";
    public string? Description => ApiData?.Description;
    public string? Notes => ApiData?.Notes;
    public string? BookingsLabel => ApiData?.Bookings is { Count: > 0 } bookings
        ? string.Join(Environment.NewLine, bookings.Select(booking =>
            $"{booking.Provider} · {booking.BookingNumber} · {booking.Price:0.##} {booking.Currency} · {BookingStatus(booking.Status)}"))
        : null;
    public bool HasBooking => ApiData?.Bookings is { Count: > 0 };
    public string? FirstBookingStatus => HasBooking ? BookingStatus(ApiData!.Bookings![0].Status) : null;
    public string? TransportLabel => TransportMode switch
    {
        "walk" => "Пішки", "car" => "Автомобіль", "flight" => "Авіапереліт", "rail" => "Потяг",
        "bus" => "Автобус", "sea" => "Морський транспорт", "metro" => "Метро", _ => null,
    };
    internal ApiEvent? ApiData { get; init; }

    private static string BookingStatus(string status) => status switch
    {
        "confirmed" => "Підтверджене", "cancelled" => "Скасоване", _ => "Очікує підтвердження",
    };

    private static string Duration(TimeSpan duration) =>
        duration.TotalMinutes < 1 ? "< 1 хв" :
        duration.TotalHours < 1 ? $"{duration.Minutes} хв" :
        duration.Minutes == 0 ? $"{(int)duration.TotalHours} год" : $"{(int)duration.TotalHours} год {duration.Minutes} хв";
}

public sealed record Trip(string Name, string Destination, TravelRoute? Route, IReadOnlyList<TripEvent> Events)
{
    public int Id { get; init; }
    public string RouteName { get; init; } = Route?.Name ?? "Без маршруту";
    public string? RouteDescription => Route?.Description;
    public string Period { get; init; } = Events.Count > 0
        ? $"{Events[0].StartsAt:dd.MM.yyyy} – {Events[^1].StartsAt:dd.MM.yyyy}"
        : "";
    public string Description { get; init; } = Route?.Description ?? "";
    public string CoverPath { get; init; } = "/images/travel-05.jpg";
    public string StatusLabel => ApiData?.Status switch
    {
        "active" => "Активна", "completed" => "Завершена", "cancelled" => "Скасована",
        "draft" => "Чернетка", _ => "Запланована",
    };
    public string TravelTypeLabel => ApiData?.TravelType == "group" || ApiData is { TravelType: null, MemberNames.Count: > 1 }
        ? "Групова" : "Індивідуальна";
    public string Category => ApiData?.Category switch
    {
        "City break" => "Міська подорож", "Beach" => "Відпочинок біля моря",
        "Adventure" => "Активний відпочинок", "Cultural" => "Культурна подорож", "Family" => "Сімейна подорож",
        { } category => category, _ => "",
    };
    public string HeaderDetails => $"{Destination} · {Period}";
    public string TravelSummary => string.IsNullOrWhiteSpace(Category)
        ? $"{TravelTypeLabel} подорож" : $"{Category} · {TravelTypeLabel.ToLowerInvariant()} подорож";
    public string PlanningNotes => ApiData?.PlanningNotes ?? "";
    public string Visibility => ApiData?.IsPublic == true ? "Відкрита" : "Приватна";
    public string MemberNames => string.Join(", ", ApiData?.MemberNames ?? []);
    internal ApiTrip? ApiData { get; init; }
}

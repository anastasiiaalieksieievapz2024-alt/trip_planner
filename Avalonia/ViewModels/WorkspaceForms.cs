using System;
using System.Globalization;
using System.Linq;
using TripPlanner.Avalonia.Models;
using static TripPlanner.Avalonia.ViewModels.EditorViewModel;

namespace TripPlanner.Avalonia.ViewModels;

internal static class WorkspaceForms
{
    internal static readonly EditorChoice[] Statuses =
    [
        new("planned", "Запланована"), new("active", "Активна"), new("completed", "Завершена"),
        new("draft", "Чернетка"), new("cancelled", "Скасована"),
    ];

    internal static readonly EditorChoice[] TravelTypes = [new("solo", "Індивідуальна"), new("group", "Групова")];

    internal static readonly EditorChoice[] PointTypes =
    [
        new("1", "Транспорт"), new("2", "Проживання"), new("3", "Трансфер"),
        new("4", "Активність"), new("5", "Ресторан"),
    ];

    internal static readonly EditorChoice[] TransportModes =
    [
        new("", "Без уточнення"), new("walk", "Пішки"), new("car", "Автомобіль"), new("flight", "Авіапереліт"),
        new("rail", "Потяг"), new("bus", "Автобус"), new("sea", "Морський транспорт"), new("metro", "Метро"),
    ];

    internal static EditorViewModel TripEditor(ApiTrip? trip, EditorChoice[] categories, EditorChoice[] templates)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var fields = new System.Collections.Generic.List<EditorField>
        {
            Input("name", "Назва", trip?.TripName, true, 150), Input("destination", "Напрямок", trip?.Destination, true),
            Input("start", "Дата початку (РРРР-ММ-ДД)", Day(trip?.StartDate ?? today), true, 10),
            Input("end", "Дата завершення (РРРР-ММ-ДД)", Day(trip?.EndDate ?? today), true, 10),
            Select("category", "Категорія", trip?.TripCategoryId.ToString(CultureInfo.InvariantCulture), categories),
            Select("type", "Тип подорожі", trip?.TravelType ?? "solo", TravelTypes),
            Select("status", "Статус", trip?.Status ?? "planned", Statuses),
            Input("description", "Опис", trip?.Description, max: 2000),
            Input("notes", "Нотатки планування", trip?.PlanningNotes, max: 1000),
            Input("cover", "Посилання на обкладинку", trip?.CoverUrl, max: 1600),
            Flag("public", "Спільний доступ", trip?.IsPublic ?? false),
        };
        if (trip is null)
        {
            fields.Insert(5, Select("template", "Шаблон маршруту", "0", templates));
        }

        return new(trip is null ? "Створити подорож" : "Редагувати подорож", fields, form =>
        {
            if (form.Date("start") is not { } start || form.Date("end") is not { } end || end < start)
            {
                return "Вкажіть дати у форматі РРРР-ММ-ДД. Завершення має бути не раніше початку.";
            }
            if (form.Optional("cover") is { } cover && !cover.StartsWith("/images/", StringComparison.Ordinal)
                && (!Uri.TryCreate(cover, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
            {
                return "Вкажіть HTTPS-посилання або шлях із /images/.";
            }
            return null;
        });
    }

    internal static ApiTripWrite TripRequest(EditorViewModel editor, bool create)
    {
        var template = create ? editor.Integer("template") : 0;
        return new(editor.Text("name"), editor.Text("destination"), editor.Date("start")!.Value,
            editor.Date("end")!.Value, editor.Optional("description"), editor.Optional("notes"),
            editor.Integer("category"), editor.True("public"), editor.Optional("cover"), editor.Text("type"),
            editor.Text("status"), template, create && template == 0);
    }

    internal static ApiTripWrite TripVisibility(ApiTrip trip, bool isPublic) =>
        new(trip.TripName, trip.Destination, trip.StartDate, trip.EndDate, trip.Description, trip.PlanningNotes,
            trip.TripCategoryId, isPublic, trip.CoverUrl, trip.TravelType ?? "solo", trip.Status ?? "planned");

    internal static EditorViewModel EventEditor(ApiTrip trip, ApiEvent? point)
    {
        var first = point?.StartDateTime ?? trip.StartDate.ToDateTime(new TimeOnly(9, 0));
        return new(point is null ? "Додати подію" : "Редагувати подію",
        [
            Input("title", "Назва", point?.Title, true),
            Select("type", "Категорія події", (point?.ItineraryItemTypeId ?? 4).ToString(CultureInfo.InvariantCulture), PointTypes),
            Select("transport", "Спосіб пересування", point?.TransportMode ?? "", TransportModes),
            Input("start", "Початок (РРРР-ММ-ДД ГГ:ХХ)", Timestamp(first), true, 16),
            Input("end", "Завершення (РРРР-ММ-ДД ГГ:ХХ)", Timestamp(point?.EndDateTime ?? first.AddHours(1)), true, 16),
            Input("address", "Адреса", point?.Address, max: 400),
            Input("lat", "Широта", Coordinate(point?.Latitude), max: 24),
            Input("lon", "Довгота", Coordinate(point?.Longitude), max: 24),
            Input("description", "Опис", point?.Description, max: 2000),
            Input("notes", "Нотатки", point?.Notes, max: 1000),
        ], form => ValidateEvent(form, trip));
    }

    internal static ApiEventWrite EventRequest(EditorViewModel editor) =>
        new(editor.Integer("type"), editor.Text("title"), editor.Optional("description"), editor.Time("start")!.Value,
            editor.Time("end")!.Value, editor.Optional("address"), editor.Decimal("lat"), editor.Decimal("lon"),
            editor.Optional("notes"), editor.Optional("transport"));

    internal static ApiEventWrite ExistingEventRequest(ApiEvent item, ApiBookingWrite booking) =>
        new(item.ItineraryItemTypeId ?? 4, item.Title, item.Description, item.StartDateTime, item.EndDateTime, item.Address,
            item.Latitude, item.Longitude, item.Notes, item.TransportMode, booking);

    private static string? ValidateEvent(EditorViewModel form, ApiTrip trip)
    {
        if (form.Time("start") is not { } start || form.Time("end") is not { } end || end < start)
        {
            return "Вкажіть початок і завершення у форматі РРРР-ММ-ДД ГГ:ХХ. Завершення має бути не раніше початку.";
        }
        if (DateOnly.FromDateTime(start) < trip.StartDate || DateOnly.FromDateTime(end) > trip.EndDate)
        {
            return "Дата події має бути в межах дат подорожі.";
        }
        if ((form.Optional("lat") is not null || form.Optional("lon") is not null)
            && (form.Decimal("lat") is not (>= -90 and <= 90) || form.Decimal("lon") is not (>= -180 and <= 180)))
        {
            return "Вкажіть обидві координати в межах допустимого діапазону.";
        }
        return null;
    }

    internal static string? Day(DateOnly? value) => value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    internal static string Timestamp(DateTime value) => value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    private static string? Coordinate(decimal? value) => value?.ToString(CultureInfo.InvariantCulture);
}

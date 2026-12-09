using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.ViewModels;

public partial class RoutePointEditorViewModel(RoutePoint? point) : ViewModelBase
{
    public string Title { get; } = point is null ? "Додати точку" : "Редагувати точку";
    public IReadOnlyList<EditorChoice> Categories { get; } = WorkspaceForms.PointTypes;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    public partial EditorChoice? Category { get; set; } = WorkspaceForms.PointTypes.FirstOrDefault(
        choice => choice.Value == (point?.ApiData?.ItineraryItemTypeId ?? 4).ToString(CultureInfo.InvariantCulture));

    [ObservableProperty]
    public partial string? Description { get; set; } = point?.ApiData?.Description;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(DateError))]
    public partial string? Start { get; set; } =
        WorkspaceForms.Timestamp(point?.ApiData?.StartDateTime ?? DateTime.Today.AddHours(9));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(DateError))]
    public partial string? End { get; set; } =
        WorkspaceForms.Timestamp(point?.ApiData?.EndDateTime ?? DateTime.Today.AddHours(10));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    public partial string? Name { get; set; } = point?.Name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    public partial string? Address { get; set; } = point?.Address;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(CoordinateError))]
    public partial string? Latitude { get; set; } = point?.Latitude?.ToString(CultureInfo.CurrentCulture);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(CoordinateError))]
    public partial string? Longitude { get; set; } = point?.Longitude?.ToString(CultureInfo.CurrentCulture);

    public string? CoordinateError => CoordinatesAreValid()
        ? null
        : "Вкажіть обидві координати. Широта від −90 до 90, довгота від −180 до 180.";

    public string? DateError => DatesAreValid() ? null : "Вкажіть початок і завершення у форматі РРРР-ММ-ДД ГГ:ХХ.";

    public bool CanSave => Name?.Trim().Length is > 0 and <= 200
        && (Address?.Trim().Length ?? 0) <= 400 && CoordinatesAreValid() && DatesAreValid() && Category is not null;

    public RoutePoint? CreateResult()
    {
        if (!CanSave)
        {
            return null;
        }
        var name = Name!.Trim();
        var address = Address?.Trim() ?? "";
        var latitude = ParseCoordinate(Latitude);
        var longitude = ParseCoordinate(Longitude);
        return new RoutePoint(name, address, latitude, longitude)
        {
            ApiData = new(int.Parse(Category!.Value, CultureInfo.InvariantCulture), point?.ApiData?.Sequence ?? 0,
                name, string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(), ReadStart()!.Value,
                ReadEnd()!.Value, address, latitude, longitude, point?.ApiData?.RoutePointId ?? 0),
        };
    }

    private bool DatesAreValid() => ReadStart() is { } start && ReadEnd() is { } end && end >= start;
    private DateTime? ReadStart() => ReadTime(Start, point?.ApiData?.StartDateTime);
    private DateTime? ReadEnd() => ReadTime(End, point?.ApiData?.EndDateTime);

    private static DateTime? ReadTime(string? value, DateTime? original) =>
        original is { } unchanged && value == WorkspaceForms.Timestamp(unchanged) ? unchanged
        : DateTime.TryParseExact(value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time : null;

    private bool CoordinatesAreValid() =>
        (string.IsNullOrWhiteSpace(Latitude) && string.IsNullOrWhiteSpace(Longitude))
        || (ParseCoordinate(Latitude) is >= -90 and <= 90 && ParseCoordinate(Longitude) is >= -180 and <= 180);

    private static decimal? ParseCoordinate(string? text) =>
        decimal.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var value) ? value : null;
}

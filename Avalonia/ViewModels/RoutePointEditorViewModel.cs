using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.ViewModels;

public partial class RoutePointEditorViewModel(RoutePoint? point) : ViewModelBase
{
    public string Title { get; } = point is null ? "Додати точку" : "Редагувати точку";
    public IReadOnlyList<EditorChoice> Categories { get; } = WorkspaceForms.PointTypes;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CategoryError))]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial EditorChoice? Category { get; set; } = WorkspaceForms.PointTypes.FirstOrDefault(
        choice => choice.Value == (point?.ApiData?.ItineraryItemTypeId ?? 4).ToString(CultureInfo.InvariantCulture));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DescriptionError))]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string? Description { get; set; } = point?.ApiData?.Description;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(DateError))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string? Start { get; set; } =
        WorkspaceForms.Timestamp(point?.ApiData?.StartDateTime ?? DateTime.Today.AddHours(9));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(DateError))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string? End { get; set; } =
        WorkspaceForms.Timestamp(point?.ApiData?.EndDateTime ?? DateTime.Today.AddHours(10));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameError))]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string? Name { get; set; } = point?.Name;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AddressError))]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string? Address { get; set; } = point?.Address;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(CoordinateError))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string? Latitude { get; set; } = point?.Latitude?.ToString(CultureInfo.CurrentCulture);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyPropertyChangedFor(nameof(CoordinateError))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string? Longitude { get; set; } = point?.Longitude?.ToString(CultureInfo.CurrentCulture);

    public string? NameError => Name?.Trim().Length switch
    {
        null or 0 => "Вкажіть назву точки.",
        > 200 => "Назва має містити до 200 символів.",
        _ => null,
    };
    public string? AddressError => Address?.Trim().Length > 400 ? "Адреса має містити до 400 символів." : null;
    public string? DescriptionError => Description?.Trim().Length > 2000 ? "Опис має містити до 2000 символів." : null;
    public string? CategoryError => Category is null ? "Виберіть категорію точки." : null;

    public string? CoordinateError => CoordinatesAreValid()
        ? null
        : "Вкажіть обидві координати. Широта від −90 до 90, довгота від −180 до 180.";

    public string? DateError => (ReadStart(), ReadEnd()) switch
    {
        (DateTime start, DateTime end) when end < start => "Завершення має бути не раніше початку.",
        (DateTime, DateTime) => null,
        _ => "Вкажіть початок і завершення у форматі РРРР-ММ-ДД ГГ:ХХ.",
    };

    public bool CanSave => NameError is null && AddressError is null && DescriptionError is null
        && DateError is null && CoordinateError is null && CategoryError is null;

    internal event Action<RoutePoint?>? CloseRequested;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        if (CreateResult() is { } pointToSave)
        {
            CloseRequested?.Invoke(pointToSave);
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(null);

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

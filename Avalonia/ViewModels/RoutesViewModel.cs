using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TripPlanner.Avalonia.Mapping;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;

namespace TripPlanner.Avalonia.ViewModels;

public partial class RoutesViewModel : ViewModelBase
{
    private readonly IRoutePointDialog _dialog;
    private readonly IRouteService _routeService;
    private readonly IRouteMapper _mapper;
    private TravelApi? _api;

    internal RoutesViewModel(IReadOnlyList<TravelRoute> routes, IRoutePointDialog dialog, IRouteService routeService, IRouteMapper mapper)
    {
        _dialog = dialog;
        _routeService = routeService;
        _mapper = mapper;
        SetRoutes(routes, null);
    }

    public ObservableCollection<TravelRoute> Routes { get; } = [];

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddPointCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditPointCommand))]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    public partial bool IsEditing { get; set; }

    public bool IsBusy => IsEditing;

    internal void SetRoutes(IReadOnlyList<TravelRoute> routes, TravelApi? api)
    {
        var previous = ReferenceEquals(_api, api) ? SelectedRoute : null;
        var previousPointId = SelectedPoint?.ApiData?.RoutePointId;
        if (IsRouteOpen && (previous is null || !routes.Any(route => route.Id == previous.Id)))
        {
            ShowRoutesList();
        }
        _api = api;
        Routes.Clear();
        foreach (var route in routes)
        {
            Routes.Add(route);
        }
        SelectedRoute = Routes.FirstOrDefault(route => ReferenceEquals(route, previous)
            || route.Id > 0 && route.Id == previous?.Id) ?? Routes.FirstOrDefault();
        if (previousPointId is > 0 && SelectedRoute is { Id: > 0 } selected && selected.Id == previous?.Id)
        {
            SelectedPoint = selected.Points.FirstOrDefault(point => point.ApiData?.RoutePointId == previousPointId);
        }
        ErrorMessage = null;
        RebuildRouteActions();
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddPointCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditPointCommand))]
    public partial TravelRoute? SelectedRoute { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditPointCommand))]
    public partial RoutePoint? SelectedPoint { get; set; }

    partial void OnSelectedRouteChanged(TravelRoute? value)
    {
        SelectedPoint = null;
        Notice = null;
        RebuildRouteActions();
    }

    partial void OnIsEditingChanged(bool value) => NotifyRouteCommands();

    private bool CanAddPoint() => !IsEditing && SelectedRoute is { CanEditPoints: true };

    private bool CanEditPoint() => CanAddPoint() && SelectedPoint is not null;

    [RelayCommand(CanExecute = nameof(CanAddPoint))]
    private Task AddPointAsync() => SavePointAsync(null);

    [RelayCommand(CanExecute = nameof(CanEditPoint))]
    private Task EditPointAsync() => SelectedPoint is { } point ? SavePointAsync(point) : Task.CompletedTask;

    private async Task SavePointAsync(RoutePoint? selected)
    {
        if (!CanAddPoint() || SelectedRoute is not { } route)
        {
            return;
        }

        var api = _api;
        ErrorMessage = null;
        IsEditing = true;
        try
        {
            if (await _dialog.EditAsync(selected) is not { } updated || !Routes.Contains(route))
            {
                return;
            }

            if (api is not null)
            {
                var saved = await _routeService.SavePointAsync(route, selected, updated, CancellationToken.None);
                ReplaceRoute(route, saved);
                return;
            }

            if (selected is null)
            {
                route.Points.Add(updated);
            }
            else if (route.Points.IndexOf(selected) is var index && index >= 0)
            {
                route.Points[index] = updated;
            }
            SelectedPoint = updated;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException)
        {
            if (ReferenceEquals(_api, api))
            {
                ErrorMessage = error is HttpRequestException { StatusCode: not null } or InvalidOperationException ? error.Message
                    : "Не вдалося зберегти точку. Перевірте з’єднання та права доступу.";
            }
        }
        finally
        {
            IsEditing = false;
        }
    }
}

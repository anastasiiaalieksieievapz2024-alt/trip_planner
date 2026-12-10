using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TripPlanner.Avalonia.Mapping;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;
using static TripPlanner.Avalonia.ViewModels.EditorViewModel;

namespace TripPlanner.Avalonia.ViewModels;

public partial class RoutesViewModel
{
    private IWorkspaceDialog? _workspaceDialog;
    private Func<int?, int?, Task>? _reload;
    private Action<int>? _openTrip;

    [ObservableProperty]
    public partial WorkspaceCollectionViewModel? RouteComments { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPointComments))]
    public partial WorkspaceCollectionViewModel? PointComments { get; set; }
    public bool HasPointComments => PointComments is not null;

    [ObservableProperty]
    public partial string? Notice { get; set; }

    [ObservableProperty]
    public partial bool IsRouteOpen { get; set; }

    [ObservableProperty]
    public partial int RouteTab { get; set; }

    [RelayCommand]
    internal void OpenRoute(TravelRoute? route)
    {
        if (route is not null)
        {
            if (!IsRouteOpen || SelectedRoute?.Id != route.Id)
            {
                RouteTab = 0;
            }
            SelectedRoute = route;
            IsRouteOpen = true;
        }
    }

    [RelayCommand]
    internal void ShowRoutesList()
    {
        IsRouteOpen = false;
        RouteTab = 0;
    }

    internal void ConnectWorkspace(IWorkspaceDialog dialog, Func<int?, int?, Task> reload, Action<int> openTrip)
    {
        _workspaceDialog = dialog;
        _reload = reload;
        _openTrip = openTrip;
    }

    partial void OnSelectedPointChanged(RoutePoint? value)
    {
        RebuildPointComments();
        DeletePointCommand.NotifyCanExecuteChanged();
    }

    private void RebuildRouteActions()
    {
        if (SelectedRoute is { Id: > 0 } route && _api is { } api && _workspaceDialog is { } dialog
            && api.Allows("read:comments"))
        {
            RouteComments = WorkspaceComments.Create(api, dialog, $"routes/{route.Id}/comments",
                route.TripId is not null && route.OwnsRoute);
        }
        else
        {
            RouteComments = null;
        }
        NotifyRouteCommands();
        RebuildPointComments();
    }

    private void RebuildPointComments()
    {
        PointComments = _api is { } api && _workspaceDialog is { } dialog
            && api.Allows("read:comments") && SelectedRoute is { } route && SelectedPoint?.ApiData is { RoutePointId: > 0 } point
            ? WorkspaceComments.Create(api, dialog, route.TripId is { } tripId
                    ? $"trips/{tripId}/itinerary/{point.RoutePointId}/comments"
                    : $"routes/{route.Id}/points/{point.RoutePointId}/comments",
                route.TripId is not null && route.OwnsRoute)
            : null;
    }

    private void NotifyRouteCommands()
    {
        CreateRouteCommand.NotifyCanExecuteChanged();
        EditRouteCommand.NotifyCanExecuteChanged();
        SaveToMyRoutesCommand.NotifyCanExecuteChanged();
        DeleteRouteCommand.NotifyCanExecuteChanged();
        ShareRouteCommand.NotifyCanExecuteChanged();
        CopyRouteLinkCommand.NotifyCanExecuteChanged();
        DeletePointCommand.NotifyCanExecuteChanged();
        OpenTripCommand.NotifyCanExecuteChanged();
    }

    private bool MayCreateRoute() => !IsEditing && _api is { AccountId: not null } api && api.Allows("create:routes");
    private bool MayEditRoute() => !IsEditing && _api is not null && SelectedRoute is { CanEditDetails: true };
    private bool MayDeleteRoute() => !IsEditing && _api is not null && SelectedRoute is { OwnsRoute: true };
    private bool MaySaveToMyRoutes() => MayCreateRoute() && SelectedRoute is not null && _api!.Allows("read:itinerary");
    private bool MayShareRoute() => MayDeleteRoute() && SelectedRoute is { TripId: null } && _api!.Allows("share:routes");
    private bool MayCopyLink() => !IsEditing && _api is not null && SelectedRoute is not null;
    private bool MayDeletePoint() => CanEditPoint() && _workspaceDialog is not null;
    private bool MayOpenTrip() => SelectedRoute?.TripId is not null;

    [RelayCommand(CanExecute = nameof(MayOpenTrip))]
    private void OpenTrip()
    {
        if (SelectedRoute?.TripId is { } id)
        {
            _openTrip?.Invoke(id);
        }
    }

    [RelayCommand(CanExecute = nameof(MayCreateRoute))]
    private Task CreateRouteAsync() => EditRouteAsync(null);

    [RelayCommand(CanExecute = nameof(MayEditRoute))]
    private Task EditRouteAsync() => EditRouteAsync(SelectedRoute);

    private Task EditRouteAsync(TravelRoute? route) => RunRouteActionAsync(async (service, dialog) =>
    {
        var details = route is null ? null : _mapper.ToEditor(await service.ReadAsync(route.Id, CancellationToken.None));
        var editor = new EditorViewModel(route is null ? "Створити маршрут" : "Редагувати маршрут",
            [Input("name", "Назва", details?.Title, true, 150), Input("description", "Опис", details?.Notes, max: 2000)]);
        if (await dialog.EditAsync(editor))
        {
            var request = _mapper.ToUpdate(new RouteEditModel(editor.Text("name"), editor.Optional("description")));
            var id = await service.SaveAsync(route?.Id, request);
            await _reload!(id, null);
        }
    });

    [RelayCommand(CanExecute = nameof(MaySaveToMyRoutes))]
    private Task SaveToMyRoutesAsync() => RunRouteActionAsync(async (service, dialog) =>
    {
        if (SelectedRoute is { } route && await dialog.ConfirmAsync("Додати до моїх маршрутів?",
            $"«{route.Name}» буде збережено як окремий приватний маршрут, який можна редагувати."))
        {
            await _reload!(await service.SaveToMyRoutesAsync(route.Id), null);
            Notice = "Маршрут додано до твоїх. Тепер його можна редагувати.";
        }
    });

    [RelayCommand(CanExecute = nameof(MayDeleteRoute))]
    private Task DeleteRouteAsync() => RunRouteActionAsync(async (service, dialog) =>
    {
        if (SelectedRoute is { } route && await dialog.ConfirmAsync("Видалити маршрут?", route.Name))
        {
            await service.DeleteAsync(route.Id);
            await _reload!(null, null);
        }
    });

    [RelayCommand(CanExecute = nameof(MayShareRoute))]
    private Task ShareRouteAsync() => RunRouteActionAsync(async (service, dialog) =>
    {
        if (SelectedRoute is { } route && await dialog.ConfirmAsync("Змінити видимість маршруту?",
            route.IsShared ? "Маршрут стане приватним." : "Маршрут стане доступним іншим користувачам планувальника."))
        {
            await service.ShareAsync(route.Id, !route.IsShared);
            await _reload!(route.Id, null);
        }
    });

    [RelayCommand(CanExecute = nameof(MayCopyLink))]
    private Task CopyRouteLinkAsync() => RunRouteActionAsync(async (_, dialog) =>
    {
        if (SelectedRoute is { } route)
        {
            await dialog.CopyAsync(WorkspaceLinks.For($"routes/{route.Id}"));
            Notice = "Посилання скопійовано.";
        }
    });

    [RelayCommand(CanExecute = nameof(MayDeletePoint))]
    private Task DeletePointAsync() => RunRouteActionAsync(async (service, dialog) =>
    {
        if (SelectedRoute is { } route && SelectedPoint is { } point
            && await dialog.ConfirmAsync("Видалити точку?", point.Name))
        {
            var saved = await service.SavePointAsync(route, point, null, CancellationToken.None);
            ReplaceRoute(route, saved);
        }
    });

    private void ReplaceRoute(TravelRoute route, TravelRoute saved)
    {
        var index = Routes.IndexOf(route);
        if (index >= 0)
        {
            var wasSelected = ReferenceEquals(SelectedRoute, route);
            Routes[index] = saved;
            if (wasSelected)
            {
                SelectedRoute = saved;
            }
        }
    }

    private async Task RunRouteActionAsync(Func<IRouteService, IWorkspaceDialog, Task> action)
    {
        if (_api is null || _workspaceDialog is not { } dialog || IsEditing)
        {
            return;
        }
        IsEditing = true;
        ErrorMessage = null;
        Notice = null;
        try
        {
            await action(_routeService, dialog);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException or IOException)
        {
            ErrorMessage = error is HttpRequestException { StatusCode: not null } or InvalidOperationException
                ? error.Message : "Не вдалося виконати дію з маршрутом.";
        }
        finally
        {
            IsEditing = false;
        }
    }
}

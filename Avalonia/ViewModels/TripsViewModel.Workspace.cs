using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;

namespace TripPlanner.Avalonia.ViewModels;

public partial class TripsViewModel
{
    private const int PageSize = 10;
    private IWorkspaceDialog? _workspaceDialog;
    private Func<int?, int?, Task>? _reload;
    private Func<IEnumerable<TravelRoute>>? _routes;
    private Action<int>? _openRoute;
    private IReadOnlyList<Trip> _allTrips = [];
    private int _page = 1;
    private int _pages = 1;

    public IReadOnlyList<EditorChoice> StatusOptions { get; } = [new("", "Усі статуси"), .. WorkspaceForms.Statuses];
    public IReadOnlyList<EditorChoice> TypeOptions { get; } = [new("", "Усі типи"), .. WorkspaceForms.TravelTypes];
    public IReadOnlyList<EditorChoice> SortOptions { get; } =
    [
        new("", "За датою початку"), new("desc", "Спочатку найпізніші"),
        new("name", "За назвою"), new("destination", "За напрямком"),
    ];

    public IReadOnlyList<EditorChoice> EventDates => [new("", "Усі дні"), .. Events
        .Select(item => DateOnly.FromDateTime(item.StartsAt)).Distinct().Select(day => new EditorChoice(
            WorkspaceForms.Day(day)!, day.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture)))];
    public IReadOnlyList<EditorChoice> EventTypes { get; } = [new("", "Усі категорії"), .. WorkspaceForms.PointTypes];
    public IReadOnlyList<EditorChoice> EventTransportModes { get; } =
        [new("", "Усі види транспорту"), .. WorkspaceForms.TransportModes.Where(option => option.Value.Length > 0)];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleEvents))]
    [NotifyPropertyChangedFor(nameof(EventDays))]
    public partial EditorChoice? EventDateFilter { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleEvents))]
    [NotifyPropertyChangedFor(nameof(EventDays))]
    public partial EditorChoice? EventTypeFilter { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleEvents))]
    [NotifyPropertyChangedFor(nameof(EventDays))]
    public partial EditorChoice? EventModeFilter { get; set; }

    public IReadOnlyList<TripEvent> VisibleEvents => Events.Where(item =>
        (string.IsNullOrEmpty(EventDateFilter?.Value) || WorkspaceForms.Day(DateOnly.FromDateTime(item.StartsAt)) == EventDateFilter.Value)
        && (string.IsNullOrEmpty(EventTypeFilter?.Value) || item.ApiData?.ItineraryItemTypeId?.ToString(CultureInfo.InvariantCulture) == EventTypeFilter.Value)
        && (string.IsNullOrEmpty(EventModeFilter?.Value) || item.ApiData?.TransportMode == EventModeFilter.Value)).ToArray();

    public IReadOnlyList<TripDay> EventDays
    {
        get
        {
            var start = SelectedTrip?.ApiData?.StartDate
                ?? (Events.Count > 0 ? DateOnly.FromDateTime(Events.Min(item => item.StartsAt)) : default);
            return VisibleEvents.OrderBy(item => item.StartsAt).GroupBy(item => DateOnly.FromDateTime(item.StartsAt))
                .Select(day => new TripDay(day.Key, Math.Max(1, day.Key.DayNumber - start.DayNumber + 1), day.ToArray()))
                .ToArray();
        }
    }

    [ObservableProperty]
    public partial string? Search { get; set; }

    [ObservableProperty]
    public partial EditorChoice? StatusFilter { get; set; }

    [ObservableProperty]
    public partial EditorChoice? TypeFilter { get; set; }

    [ObservableProperty]
    public partial EditorChoice? SortOrder { get; set; }

    [ObservableProperty]
    public partial string PageLabel { get; set; } = "";

    [ObservableProperty]
    public partial bool WorkspaceBusy { get; set; }

    [ObservableProperty]
    public partial string? WorkspaceMessage { get; set; }

    [ObservableProperty]
    public partial bool IsTripOpen { get; set; }

    [ObservableProperty]
    public partial int TripTab { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OverviewFacts))]
    public partial string ReadyDocuments { get; set; } = "—";

    public IReadOnlyList<TripFact> OverviewFacts =>
    [
        new("Тривалість", SelectedTrip?.ApiData is { } trip ? (trip.EndDate.DayNumber - trip.StartDate.DayNumber + 1).ToString() : "—", "днів у подорожі"),
        new("Учасники", SelectedTrip?.ApiData?.MemberNames?.Count.ToString() ?? "—", "у спільному плані"),
        new("Бронювання", EventsLoaded ? Events.Sum(item => item.ApiData?.Bookings?.Count ?? 0).ToString() : "—", "у маршруті"),
        new("Готові документи", ReadyDocuments, "у чеклісті"),
    ];

    public IReadOnlyList<TripEvent> UpcomingEvents => Events.Where(item => item.StartsAt >= DateTime.Now)
        .OrderBy(item => item.StartsAt).Take(4).ToArray();

    public bool HasUpcomingEvents => UpcomingEvents.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedEvent))]
    public partial TripEvent? SelectedEvent { get; set; }

    public bool HasSelectedEvent => SelectedEvent is not null;

    [ObservableProperty]
    public partial WorkspaceCollectionViewModel? Members { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDocuments))]
    public partial WorkspaceCollectionViewModel? Documents { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBookings))]
    public partial WorkspaceCollectionViewModel? Bookings { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasComments))]
    public partial WorkspaceCollectionViewModel? Comments { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEventComments))]
    public partial WorkspaceCollectionViewModel? EventComments { get; set; }

    public bool HasDocuments => Documents is not null;
    public bool HasBookings => Bookings is not null;
    public bool HasComments => Comments is not null;
    public bool HasEventComments => EventComments is not null;

    internal void ConnectWorkspace(IWorkspaceDialog dialog, Func<int?, int?, Task> reload,
        Func<IEnumerable<TravelRoute>> routes, Action<int> openRoute)
    {
        _workspaceDialog = dialog;
        _reload = reload;
        _routes = routes;
        _openRoute = openRoute;
    }

    internal void ShowTrip(int id)
    {
        var index = Array.FindIndex(FilteredTrips(), trip => trip.Id == id);
        if (index < 0)
        {
            ClearFilters();
            index = Array.FindIndex(FilteredTrips(), trip => trip.Id == id);
        }
        if (index >= 0)
        {
            var tab = SelectedTrip?.Id == id && IsTripOpen ? TripTab : 0;
            _page = index / PageSize + 1;
            RefreshPage(null, id);
            if (SelectedTrip?.Id == id)
            {
                OpenTrip(SelectedTrip, tab);
            }
        }
    }

    [RelayCommand]
    private void OpenTrip(Trip? trip) => OpenTrip(trip, 0);

    private void OpenTrip(Trip? trip, int tab)
    {
        if (trip is null)
        {
            return;
        }
        var wasOpen = IsTripOpen;
        IsTripOpen = true;
        TripTab = tab;
        if (!ReferenceEquals(SelectedTrip, trip))
        {
            SelectedTrip = trip;
        }
        else if (!wasOpen)
        {
            RefreshSelectedTrip(trip);
        }
    }

    [RelayCommand]
    internal void ShowTripList()
    {
        IsTripOpen = false;
        TripTab = 0;
        _eventsRequest?.Cancel();
        WorkspaceMessage = null;
    }

    [RelayCommand]
    private void ShowItinerary() => TripTab = 1;

    private Trip[] FilteredTrips()
    {
        var search = Search?.Trim();
        var status = StatusFilter?.Value;
        var type = TypeFilter?.Value;
        var items = _allTrips.Where(trip =>
            (string.IsNullOrEmpty(search) || trip.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || trip.Destination.Contains(search, StringComparison.CurrentCultureIgnoreCase))
            && (string.IsNullOrEmpty(status) || trip.ApiData?.Status == status)
            && (string.IsNullOrEmpty(type) || trip.ApiData?.TravelType == type));
        return (SortOrder?.Value switch
        {
            "desc" => items.OrderByDescending(trip => trip.ApiData?.StartDate),
            "name" => items.OrderBy(trip => trip.Name, StringComparer.CurrentCultureIgnoreCase),
            "destination" => items.OrderBy(trip => trip.Destination, StringComparer.CurrentCultureIgnoreCase),
            _ => items.OrderBy(trip => trip.ApiData?.StartDate),
        }).ThenBy(trip => trip.Id).ToArray();
    }

    private void RefreshPage(Trip? previous, int? preferredId = null)
    {
        var available = FilteredTrips();
        _pages = Math.Max(1, (available.Length + PageSize - 1) / PageSize);
        _page = Math.Clamp(_page, 1, _pages);
        SelectedTrip = null;
        Trips.Clear();
        foreach (var trip in available.Skip((_page - 1) * PageSize).Take(PageSize))
        {
            Trips.Add(trip);
        }
        SelectedTrip = Trips.FirstOrDefault(trip => ReferenceEquals(trip, previous)
            || trip.Id > 0 && trip.Id == (preferredId ?? previous?.Id)) ?? Trips.FirstOrDefault();
        PageLabel = available.Length == 0 ? "Подорожей немає" : $"{_page} / {_pages} · {available.Length}";
        PreviousPageCommand.NotifyCanExecuteChanged();
        NextPageCommand.NotifyCanExecuteChanged();
        NotifyWorkspaceCommands();
    }

    partial void OnSearchChanged(string? value) => ResetPage();
    partial void OnStatusFilterChanged(EditorChoice? value) => ResetPage();
    partial void OnTypeFilterChanged(EditorChoice? value) => ResetPage();
    partial void OnSortOrderChanged(EditorChoice? value) => ResetPage();
    partial void OnWorkspaceBusyChanged(bool value) => NotifyWorkspaceCommands();

    private void ResetPage()
    {
        _page = 1;
        RefreshPage(SelectedTrip);
    }

    [RelayCommand]
    private void ClearFilters()
    {
        Search = null;
        StatusFilter = StatusOptions[0];
        TypeFilter = TypeOptions[0];
        SortOrder = SortOptions[0];
    }

    private bool HasPreviousPage() => _page > 1;
    private bool HasNextPage() => _page < _pages;

    [RelayCommand(CanExecute = nameof(HasPreviousPage))]
    private void PreviousPage() { _page--; RefreshPage(null); }

    [RelayCommand(CanExecute = nameof(HasNextPage))]
    private void NextPage() { _page++; RefreshPage(null); }

    partial void OnSelectedEventChanged(TripEvent? value)
    {
        var trip = SelectedTrip?.ApiData;
        EventComments = _api is { } api && _workspaceDialog is { } dialog && trip is not null
            && value?.ApiData is { } item && api.Allows("read:comments")
            ? WorkspaceComments.Create(api, dialog, $"trips/{trip.TripId}/itinerary/{item.ItemId}/comments", trip.CanManage)
            : null;
        NotifyWorkspaceCommands();
    }

    private static bool CanCollaborate(ApiTrip trip) => trip.CanManage || trip.CanCollaborate;

    private void BuildCollections()
    {
        if (SelectedTrip?.ApiData is not { } trip || _api is not { } api || _workspaceDialog is not { } dialog)
        {
            Members = Documents = Bookings = Comments = EventComments = null;
            NotifyWorkspaceCommands();
            return;
        }
        var builder = new TripCollections(api, dialog, trip);
        Members = builder.Members();
        Documents = CanCollaborate(trip) ? builder.Documents() : null;
        ReadyDocuments = "—";
        if (Documents is { } documents && IsTripOpen)
        {
            documents.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(WorkspaceCollectionViewModel.Loaded) && ReferenceEquals(Documents, documents))
                {
                    UpdateDocumentCount(documents);
                }
            };
            documents.Rows.CollectionChanged += (_, _) =>
            {
                if (ReferenceEquals(Documents, documents) && documents.Loaded)
                {
                    UpdateDocumentCount(documents);
                }
            };
            _ = documents.EnsureLoadedAsync();
        }
        Bookings = CanCollaborate(trip) ? builder.Bookings(() => Events, () => ReloadEventsAsync(trip.TripId)) : null;
        Comments = api.Allows("read:comments") ? WorkspaceComments.Create(api, dialog,
            $"trips/{trip.TripId}/comments", trip.CanManage) : null;
        NotifyWorkspaceCommands();
    }

    private bool MayCreateTrip() => !WorkspaceBusy && _api is { AccountId: not null } api
        && api.Allows("create:trips") && api.Allows("read:routes");

    private void UpdateDocumentCount(WorkspaceCollectionViewModel documents) =>
        ReadyDocuments = $"{documents.Rows.Count(row => row.Data is ApiDocument { Ready: true })} / {documents.Rows.Count}";
    private bool MayImportTrips() => MayCreateTrip() && _api!.Allows("create:routes");
    private bool MayManageTrip() => !WorkspaceBusy && _api is not null && SelectedTrip?.ApiData is { CanManage: true };
    private bool MayCopyLink() => !WorkspaceBusy && SelectedTrip?.ApiData is not null;
    private bool MayOpenRoute() => SelectedTrip?.ApiData?.RouteId is not null;
    private bool MayAddEvent() => !WorkspaceBusy && _api is not null && SelectedTrip?.ApiData is { } trip && CanCollaborate(trip);
    private bool MayEditEvent() => MayAddEvent() && SelectedEvent?.ApiData is not null;
    private bool MayEditEventAt(TripEvent? item) => MayAddEvent() && item?.ApiData is not null;
    private bool MayShowEventOnMap(TripEvent? item) => item is { HasCoordinates: true };
    private bool MayShowEventComments(TripEvent? item) =>
        _api is { } api && api.Allows("read:comments") && item?.ApiData is not null;

    private void NotifyWorkspaceCommands()
    {
        CreateTripCommand.NotifyCanExecuteChanged();
        EditTripCommand.NotifyCanExecuteChanged();
        DeleteTripCommand.NotifyCanExecuteChanged();
        ImportTripsCommand.NotifyCanExecuteChanged();
        ChangeTripVisibilityCommand.NotifyCanExecuteChanged();
        CopyTripLinkCommand.NotifyCanExecuteChanged();
        OpenRouteCommand.NotifyCanExecuteChanged();
        AddEventCommand.NotifyCanExecuteChanged();
        EditEventCommand.NotifyCanExecuteChanged();
        DeleteEventCommand.NotifyCanExecuteChanged();
        EditEventAtCommand.NotifyCanExecuteChanged();
        DeleteEventAtCommand.NotifyCanExecuteChanged();
        ShowEventCommentsCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(MayCreateTrip))]
    private Task CreateTripAsync() => EditTripAsync(null);

    [RelayCommand(CanExecute = nameof(MayManageTrip))]
    private Task EditTripAsync() => EditTripAsync(SelectedTrip?.ApiData);

    private Task EditTripAsync(ApiTrip? trip) => RunWorkspaceActionAsync(async (api, dialog) =>
    {
        var categories = (await api.CategoriesAsync()).Select(category => new EditorChoice(
            category.TripCategoryId.ToString(CultureInfo.InvariantCulture), category.Name)).ToArray();
        if (categories.Length == 0)
        {
            throw new InvalidOperationException("Web API не повернув категорій подорожей.");
        }
        EditorChoice[] templates = [new("0", "Порожній маршрут"), .. _routes!().Where(route => route.TripId is null)
            .Select(route => new EditorChoice(route.Id.ToString(CultureInfo.InvariantCulture), route.Name))];
        var editor = WorkspaceForms.TripEditor(trip, categories, templates);
        if (await dialog.EditAsync(editor))
        {
            var id = await api.SaveTripAsync(trip?.TripId, WorkspaceForms.TripRequest(editor, trip is null));
            await _reload!(null, id);
        }
    });

    [RelayCommand(CanExecute = nameof(MayManageTrip))]
    private Task DeleteTripAsync() => RunWorkspaceActionAsync(async (api, dialog) =>
    {
        if (SelectedTrip?.ApiData is { } trip && await dialog.ConfirmAsync("Видалити подорож?", trip.TripName))
        {
            await api.DeleteTripAsync(trip.TripId);
            await _reload!(null, null);
        }
    });

    [RelayCommand(CanExecute = nameof(MayImportTrips))]
    private Task ImportTripsAsync() => RunWorkspaceActionAsync(async (api, dialog) =>
    {
        if (await dialog.ConfirmAsync("Імпортувати демоподорожі?", "Додати демонстраційні подорожі до вашого облікового запису?"))
        {
            await api.ImportTripsAsync();
            await _reload!(null, null);
        }
    });

    [RelayCommand(CanExecute = nameof(MayManageTrip))]
    private Task ChangeTripVisibilityAsync() => RunWorkspaceActionAsync(async (api, dialog) =>
    {
        if (SelectedTrip?.ApiData is { } trip && await dialog.ConfirmAsync("Змінити видимість подорожі?",
            trip.IsPublic ? "Подорож стане приватною." : "Подорож стане доступною іншим користувачам планувальника."))
        {
            await api.SaveTripAsync(trip.TripId, WorkspaceForms.TripVisibility(trip, !trip.IsPublic));
            await _reload!(null, trip.TripId);
        }
    });

    [RelayCommand(CanExecute = nameof(MayCopyLink))]
    private Task CopyTripLinkAsync() => RunWorkspaceActionAsync(async (_, dialog) =>
    {
        if (SelectedTrip?.ApiData is { } trip)
        {
            await dialog.CopyAsync(WorkspaceLinks.For($"trips/{trip.TripId}"));
            WorkspaceMessage = "Посилання скопійовано.";
        }
    });

    [RelayCommand(CanExecute = nameof(MayOpenRoute))]
    private void OpenRoute()
    {
        if (SelectedTrip?.ApiData?.RouteId is { } id)
        {
            _openRoute?.Invoke(id);
        }
    }

    [RelayCommand(CanExecute = nameof(MayAddEvent))]
    private Task AddEventAsync() => EditEventAsync(null);

    [RelayCommand(CanExecute = nameof(MayEditEvent))]
    private Task EditEventAsync() => EditEventAsync(SelectedEvent?.ApiData);

    [RelayCommand(CanExecute = nameof(MayEditEventAt))]
    private Task EditEventAtAsync(TripEvent? item)
    {
        SelectedEvent = item;
        return EditEventAsync(item?.ApiData);
    }

    [RelayCommand(CanExecute = nameof(MayEditEventAt))]
    private Task DeleteEventAtAsync(TripEvent? item)
    {
        SelectedEvent = item;
        return DeleteEventAsync();
    }

    [RelayCommand(CanExecute = nameof(MayShowEventOnMap))]
    private void ShowEventOnMap(TripEvent? item)
    {
        SelectedEvent = item;
        TripTab = 2;
    }

    [RelayCommand(CanExecute = nameof(MayShowEventComments))]
    private void ShowEventComments(TripEvent? item)
    {
        SelectedEvent = item;
        TripTab = 7;
    }

    private Task EditEventAsync(ApiEvent? item) => RunWorkspaceActionAsync(async (api, dialog) =>
    {
        if (SelectedTrip?.ApiData is not { } trip)
        {
            return;
        }
        var editor = WorkspaceForms.EventEditor(trip, item);
        if (await dialog.EditAsync(editor))
        {
            await api.SaveEventAsync(trip.TripId, item?.ItemId, WorkspaceForms.EventRequest(editor));
            await ReloadEventsAsync(trip.TripId);
            Bookings = new TripCollections(api, dialog, trip).Bookings(() => Events, () => ReloadEventsAsync(trip.TripId));
        }
    });

    [RelayCommand(CanExecute = nameof(MayEditEvent))]
    private Task DeleteEventAsync() => RunWorkspaceActionAsync(async (api, dialog) =>
    {
        if (SelectedTrip?.ApiData is { } trip && SelectedEvent?.ApiData is { } item
            && await dialog.ConfirmAsync("Видалити подію?", item.Title))
        {
            await api.DeleteEventAsync(trip.TripId, item.ItemId);
            await ReloadEventsAsync(trip.TripId);
            Bookings = new TripCollections(api, dialog, trip).Bookings(() => Events, () => ReloadEventsAsync(trip.TripId));
        }
    });

    private async Task ReloadEventsAsync(int tripId)
    {
        if (_api is not { } api || SelectedTrip is not { } trip || trip.Id != tripId)
        {
            return;
        }
        var selectedId = SelectedEvent?.ApiData?.ItemId;
        _eventsRequest?.Cancel();
        var events = await api.LoadEventsAsync(tripId, CancellationToken.None);
        if (ReferenceEquals(SelectedTrip, trip))
        {
            Events = events;
            EventsLoaded = true;
            SelectedEvent = events.FirstOrDefault(item => item.ApiData?.ItemId == selectedId);
            EventsStatus = events.Count == 0 ? "Запланованих подій поки немає." : "";
        }
    }

    private async Task RunWorkspaceActionAsync(Func<TravelApi, IWorkspaceDialog, Task> action)
    {
        if (_api is not { } api || _workspaceDialog is not { } dialog || WorkspaceBusy)
        {
            return;
        }
        WorkspaceBusy = true;
        WorkspaceMessage = null;
        try
        {
            await action(api, dialog);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException)
        {
            WorkspaceMessage = error is HttpRequestException { StatusCode: not null } or InvalidOperationException
                ? error.Message : "Не вдалося виконати дію з подорожжю.";
        }
        finally
        {
            WorkspaceBusy = false;
        }
    }
}

public sealed record TripFact(string Label, string Value, string Detail);

public sealed record TripDay(DateOnly Date, int Number, IReadOnlyList<TripEvent> Events)
{
    public string Label => $"{Date:dd.MM.yyyy} · День {Number}";
}

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;

namespace TripPlanner.Avalonia.ViewModels;

public partial class TripsViewModel : ViewModelBase
{
    private TravelApi? _api;
    private CancellationTokenSource? _eventsRequest;

    internal TripsViewModel(IReadOnlyList<Trip> trips)
    {
        SetTrips(trips, null);
    }

    public ObservableCollection<Trip> Trips { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EventDates))]
    [NotifyPropertyChangedFor(nameof(VisibleEvents))]
    [NotifyPropertyChangedFor(nameof(EventDays))]
    [NotifyPropertyChangedFor(nameof(OverviewFacts))]
    [NotifyPropertyChangedFor(nameof(UpcomingEvents))]
    [NotifyPropertyChangedFor(nameof(HasUpcomingEvents))]
    public partial IReadOnlyList<TripEvent> Events { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OverviewFacts))]
    public partial bool EventsLoaded { get; set; }

    [ObservableProperty]
    public partial string EventsStatus { get; set; } = "";

    internal void SetTrips(IReadOnlyList<Trip> trips, TravelApi? api)
    {
        var previous = ReferenceEquals(_api, api) ? SelectedTrip : null;
        if (IsTripOpen && (previous is null || !trips.Any(trip => trip.Id == previous.Id)))
        {
            ShowTripList();
        }
        _api = api;
        _allTrips = trips;
        RefreshPage(previous);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OverviewFacts))]
    [NotifyPropertyChangedFor(nameof(EventDays))]
    public partial Trip? SelectedTrip { get; set; }

    partial void OnSelectedTripChanged(Trip? value) => RefreshSelectedTrip(value);

    private void RefreshSelectedTrip(Trip? value)
    {
        _eventsRequest?.Cancel();
        SelectedEvent = null;
        EventDateFilter = null;
        EventTypeFilter = null;
        EventModeFilter = null;
        Events = value?.Events ?? [];
        EventsLoaded = _api is null && value is not null;
        EventsStatus = value is null ? "" : Events.Count == 0 ? "Запланованих подій поки немає." : "";
        if (IsTripOpen && value is not null && _api is { } api)
        {
            var request = new CancellationTokenSource();
            _eventsRequest = request;
            _ = LoadEventsAsync(api, value, request);
        }
        BuildCollections();
    }

    private async Task LoadEventsAsync(TravelApi api, Trip trip, CancellationTokenSource request)
    {
        EventsStatus = "Завантажуємо події…";
        try
        {
            var events = await api.LoadEventsAsync(trip.Id, request.Token);
            if (!request.IsCancellationRequested)
            {
                Events = events;
                EventsLoaded = true;
                EventsStatus = events.Count == 0 ? "Запланованих подій поки немає." : "";
            }
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException)
        {
            if (!request.IsCancellationRequested)
            {
                EventsStatus = "Не вдалося завантажити події поїздки.";
            }
        }
        finally
        {
            if (ReferenceEquals(_eventsRequest, request))
            {
                _eventsRequest = null;
            }
            request.Dispose();
        }
    }
}

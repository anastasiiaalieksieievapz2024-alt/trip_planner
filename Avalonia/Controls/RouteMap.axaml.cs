using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;

namespace TripPlanner.Avalonia.Controls;

public partial class RouteMap : UserControl
{
    public static readonly StyledProperty<IEnumerable<IMapLocation>?> PointsProperty =
        AvaloniaProperty.Register<RouteMap, IEnumerable<IMapLocation>?>(nameof(Points));

    public static readonly StyledProperty<IMapLocation?> SelectedLocationProperty =
        AvaloniaProperty.Register<RouteMap, IMapLocation?>(nameof(SelectedLocation));

    public static readonly DirectProperty<RouteMap, bool> HasPointsProperty =
        AvaloniaProperty.RegisterDirect<RouteMap, bool>(nameof(HasPoints), control => control.HasPoints);

    public static readonly DirectProperty<RouteMap, bool> HasRouteProperty =
        AvaloniaProperty.RegisterDirect<RouteMap, bool>(nameof(HasRoute), control => control.HasRoute);

    public static readonly DirectProperty<RouteMap, string?> RouteStatusProperty =
        AvaloniaProperty.RegisterDirect<RouteMap, string?>(nameof(RouteStatus), control => control.RouteStatus);

    private IReadOnlyList<IMapLocation> _locations = [];
    private INotifyCollectionChanged? _subscribed;
    private CancellationTokenSource? _routeRequest;
    private bool _hasPoints;
    private bool _hasRoute;
    private string? _routeStatus;
    private IReadOnlyList<MapRouteSegment> _segments = [];
    private string? _roadSummary;
    private readonly Window? _expandedWindow;

    public RouteMap() : this(null)
    {
    }

    private RouteMap(Window? expandedWindow)
    {
        _expandedWindow = expandedWindow;
        FitCommand = new RelayCommand(() => Viewport.FitPoints(), () => HasPoints);
        ZoomInCommand = new RelayCommand(() => Viewport.ZoomBy(1), () => HasPoints);
        ZoomOutCommand = new RelayCommand(() => Viewport.ZoomBy(-1), () => HasPoints);
        CalculateCommand = new AsyncRelayCommand(CalculateAsync, CanCalculate);
        ExpandCommand = new AsyncRelayCommand(ToggleExpandedAsync);
        InitializeComponent();
        Viewport.LocationSelected += location => SetCurrentValue(SelectedLocationProperty, location);
    }

    public IMapLocation? SelectedLocation
    {
        get => GetValue(SelectedLocationProperty);
        set => SetValue(SelectedLocationProperty, value);
    }

    public IEnumerable<IMapLocation>? Points
    {
        get => GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public bool HasPoints => _hasPoints;
    public bool HasRoute => _hasRoute;
    public string? RouteStatus => _routeStatus;
    public IRelayCommand FitCommand { get; }
    public IRelayCommand ZoomInCommand { get; }
    public IRelayCommand ZoomOutCommand { get; }
    public IAsyncRelayCommand CalculateCommand { get; }
    public IAsyncRelayCommand ExpandCommand { get; }
    public string ExpandLabel => _expandedWindow is null ? "Розгорнути карту" : "Згорнути карту";

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PointsProperty && this.IsAttachedToVisualTree())
        {
            Subscribe();
        }
        else if (change.Property == SelectedLocationProperty && Viewport is { } viewport)
        {
            viewport.SelectLocation(SelectedLocation);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Subscribe();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Unsubscribe();
        _routeRequest?.Cancel();
        base.OnDetachedFromVisualTree(e);
    }

    private void Subscribe()
    {
        Unsubscribe();
        _subscribed = Points as INotifyCollectionChanged;
        if (_subscribed is not null)
        {
            _subscribed.CollectionChanged += OnPointsChanged;
        }
        RefreshPoints();
    }

    private void Unsubscribe()
    {
        if (_subscribed is not null)
        {
            _subscribed.CollectionChanged -= OnPointsChanged;
            _subscribed = null;
        }
    }

    private void OnPointsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RefreshPoints();

    private void RefreshPoints()
    {
        var locations = Points?.Where(point => point.Latitude is >= -90 and <= 90
            && point.Longitude is >= -180 and <= 180).ToArray() ?? [];
        if (!SameLocations(_locations, locations))
        {
            _routeRequest?.Cancel();
            _segments = JourneyMapRouting.Estimate(locations);
            _roadSummary = Summarize(_segments, false);
        }
        _locations = locations;
        Viewport.ShowPoints(_locations);
        Viewport.ShowRoute(_segments);
        Viewport.SelectLocation(SelectedLocation);
        SetAndRaise(HasPointsProperty, ref _hasPoints, _locations.Count > 0);
        SetAndRaise(HasRouteProperty, ref _hasRoute, _locations.Count > 1);
        SetAndRaise(RouteStatusProperty, ref _routeStatus, _roadSummary);
        FitCommand.NotifyCanExecuteChanged();
        ZoomInCommand.NotifyCanExecuteChanged();
        ZoomOutCommand.NotifyCanExecuteChanged();
        CalculateCommand.NotifyCanExecuteChanged();
    }

    private bool CanCalculate() => _routeRequest is null && _segments.Any(segment => segment.CanFollowRoads && !segment.Routed);

    private static bool SameLocations(IReadOnlyList<IMapLocation> first, IReadOnlyList<IMapLocation> second) =>
        first.Count == second.Count && first.Zip(second).All(pair =>
            pair.First.Latitude == pair.Second.Latitude && pair.First.Longitude == pair.Second.Longitude
            && pair.First.TransportMode == pair.Second.TransportMode);

    private async Task ToggleExpandedAsync()
    {
        if (_expandedWindow is not null)
        {
            _expandedWindow.Close();
            return;
        }
        if (TopLevel.GetTopLevel(this) is Window owner)
        {
            var window = new Window
            {
                Title = "Карта маршруту",
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                WindowState = WindowState.Maximized,
                Padding = new Thickness(16),
            };
            window.Classes.Add("workspace");
            var map = new RouteMap(window)
            {
                Points = Points, SelectedLocation = SelectedLocation, _locations = _locations,
                _segments = _segments, _roadSummary = _roadSummary,
            };
            window.Content = map;
            await window.ShowDialog(owner);
            if (SameLocations(_locations, map._locations))
            {
                _segments = map._segments;
                _roadSummary = map._roadSummary;
                Viewport.ShowRoute(_segments);
                SetCurrentValue(SelectedLocationProperty, map.SelectedLocation);
                SetAndRaise(RouteStatusProperty, ref _routeStatus, _roadSummary);
                CalculateCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private async Task CalculateAsync()
    {
        if (!CanCalculate())
        {
            return;
        }

        using var request = new CancellationTokenSource();
        _routeRequest = request;
        CalculateCommand.NotifyCanExecuteChanged();
        SetAndRaise(RouteStatusProperty, ref _routeStatus, "Розраховуємо шлях…");
        try
        {
            var result = await JourneyMapRouting.CalculateAsync(_segments, request.Token);
            if (!request.IsCancellationRequested)
            {
                _segments = result;
                _roadSummary = Summarize(result, true);
                Viewport.ShowRoute(_segments);
                SetAndRaise(RouteStatusProperty, ref _routeStatus, _roadSummary);
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
        }
        finally
        {
            _routeRequest = null;
            CalculateCommand.NotifyCanExecuteChanged();
        }
    }

    private static string? Summarize(IReadOnlyList<MapRouteSegment> segments, bool calculated)
    {
        if (segments.Count == 0)
        {
            return null;
        }

        var estimated = segments.Any(segment => !segment.Routed);
        var prefix = estimated ? "≈ " : "";
        var summary = $"{prefix}{segments.Sum(segment => segment.Meters) / 1000:0.#} км · {segments.Sum(segment => segment.Seconds) / 60:0} хв";
        if (calculated && segments.Any(segment => segment.CanFollowRoads && !segment.Routed))
        {
            return $"{summary}. Частину шляху дорогами не вдалося прокласти.";
        }
        return estimated ? $"{summary}. Пунктиром показано орієнтовні ділянки." : summary;
    }
}

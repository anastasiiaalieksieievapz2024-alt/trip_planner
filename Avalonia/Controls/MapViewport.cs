using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;

namespace TripPlanner.Avalonia.Controls;

public sealed class MapViewport : Control
{
    public static readonly DirectProperty<MapViewport, bool> TilesUnavailableProperty =
        AvaloniaProperty.RegisterDirect<MapViewport, bool>(nameof(TilesUnavailable), control => control.TilesUnavailable);

    private const int TileSize = 256;
    private const int MinimumZoom = 2;
    private const int MaximumZoom = 19;
    private static readonly IBrush MapBackground = new SolidColorBrush(Color.Parse("#e7e9de"));
    private static readonly IBrush MarkerBrush = new SolidColorBrush(Color.Parse("#181d15"));
    private static readonly IBrush SelectedMarkerBrush = new SolidColorBrush(Color.Parse("#8c492b"));
    private static readonly Pen MarkerOutline = new(Brushes.White, 2);
    private static readonly Pen RoutePen = new(new SolidColorBrush(Color.Parse("#8c492b")), 3,
        new DashStyle([3, 2], 0));
    private static readonly Pen RoadPen = new(new SolidColorBrush(Color.Parse("#8c492b")), 4);
    private static readonly Typeface LabelTypeface = new(FontFamily.Default, weight: FontWeight.SemiBold);

    private readonly Dictionary<Tile, Bitmap> _tiles = [];
    private readonly HashSet<Tile> _pending = [];
    private readonly Dictionary<Tile, DateTimeOffset> _retryAfter = [];
    private CancellationTokenSource? _requests;
    private IReadOnlyList<IMapLocation> _points = [];
    private IReadOnlyList<MapRouteSegment> _route = [];
    private Point _center = Project(49, 31);
    private Point? _dragStart;
    private Point _dragCenter;
    private bool _dragged;
    private bool _fitRequested = true;
    private int _selected = -1;
    private int _zoom = 5;
    private bool _tilesUnavailable;

    public bool TilesUnavailable => _tilesUnavailable;
    internal event Action<IMapLocation?>? LocationSelected;

    protected override AutomationPeer OnCreateAutomationPeer() => new MapAutomationPeer(this);

    internal void ShowPoints(IReadOnlyList<IMapLocation> points)
    {
        _points = points;
        _route = [];
        _selected = -1;
        SetAndRaise(TilesUnavailableProperty, ref _tilesUnavailable, false);
        FitPoints();
    }

    internal void FitPoints()
    {
        _fitRequested = true;
        InvalidateVisual();
    }

    internal void ZoomBy(int steps) => ZoomBy(steps, new Point(Bounds.Width / 2, Bounds.Height / 2));

    internal void ShowRoute(IReadOnlyList<MapRouteSegment> route)
    {
        _route = route;
        InvalidateVisual();
    }

    internal void SelectLocation(IMapLocation? location)
    {
        _selected = -1;
        if (location is not null)
        {
            for (var i = 0; i < _points.Count; i++)
            {
                if (ReferenceEquals(_points[i], location))
                {
                    _selected = i;
                    break;
                }
            }
        }
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var viewport = new Rect(Bounds.Size);
        if (viewport.Width <= 0 || viewport.Height <= 0)
        {
            return;
        }

        using (context.PushClip(viewport))
        {
            context.FillRectangle(MapBackground, viewport);
            if (_points.Count == 0)
            {
                return;
            }
            if (_fitRequested)
            {
                CenterOnPoints();
            }
            RenderTiles(context);

            foreach (var segment in _route)
            {
                if (segment.Path is not { Length: > 1 } pathPoints)
                {
                    continue;
                }
                var geometry = new StreamGeometry();
                using (var path = geometry.Open())
                {
                    path.BeginFigure(ScreenPosition(pathPoints[0]), false);
                    for (var i = 1; i < pathPoints.Length; i++)
                    {
                        path.LineTo(ScreenPosition(pathPoints[i]));
                    }
                    path.EndFigure(false);
                }
                context.DrawGeometry(null, segment.Routed ? RoadPen : RoutePen, geometry);
            }

            for (var i = 0; i < _points.Count; i++)
            {
                var position = ScreenPosition(_points[i]);
                context.DrawEllipse(i == _selected ? SelectedMarkerBrush : MarkerBrush, MarkerOutline, position, 12, 12);
                var number = Label((i + 1).ToString(CultureInfo.InvariantCulture), Brushes.White);
                context.DrawText(number, new Point(position.X - number.Width / 2, position.Y - number.Height / 2));
            }

            if (_selected >= 0)
            {
                var selected = _points[_selected];
                var point = ScreenPosition(selected);
                var label = Label(string.IsNullOrWhiteSpace(selected.MapDetails) ? selected.MapTitle
                    : $"{selected.MapTitle}\n{selected.MapDetails}", MarkerBrush);
                label.MaxTextWidth = Math.Max(1, Math.Min(220, viewport.Width - 20));
                var x = Math.Clamp(point.X - label.Width / 2, 4, Math.Max(4, viewport.Width - label.Width - 14));
                var y = Math.Clamp(point.Y - label.Height - 23, 4, Math.Max(4, viewport.Height - label.Height - 10));
                context.FillRectangle(Brushes.White, new Rect(x - 3, y - 3, label.Width + 8, label.Height + 8), 4);
                context.DrawText(label, new Point(x, y));
            }
        }
    }

    private void RenderTiles(DrawingContext context)
    {
        var world = 1 << _zoom;
        var left = _center.X * world - Bounds.Width / (2 * TileSize);
        var top = _center.Y * world - Bounds.Height / (2 * TileSize);
        var right = (int)Math.Ceiling(left + Bounds.Width / TileSize);
        var bottom = Math.Min(world, (int)Math.Ceiling(top + Bounds.Height / TileSize));
        for (var y = Math.Max(0, (int)Math.Floor(top)); y < bottom; y++)
        {
            for (var x = (int)Math.Floor(left); x < right; x++)
            {
                var tile = new Tile(_zoom, (x % world + world) % world, y);
                var target = new Rect((x - left) * TileSize, (y - top) * TileSize, TileSize, TileSize);
                if (_tiles.TryGetValue(tile, out var image))
                {
                    context.DrawImage(image, target);
                }
                else if (_dragStart is null && _requests is { } requests
                    && (!_retryAfter.TryGetValue(tile, out var retry) || retry <= DateTimeOffset.UtcNow)
                    && _pending.Add(tile))
                {
                    _ = LoadTileAsync(tile, requests.Token);
                }
            }
        }
    }

    private async Task LoadTileAsync(Tile tile, CancellationToken cancellationToken)
    {
        try
        {
            // Перемальовуємо карту після поточного проходу рендерингу, навіть якщо тайл уже в кеші.
            await Task.Yield();
            var data = await MapTileSource.GetAsync(tile.Zoom, tile.X, tile.Y, cancellationToken);
            if (!cancellationToken.IsCancellationRequested && data is not null)
            {
                using var stream = new MemoryStream(data);
                _tiles[tile] = new Bitmap(stream);
                _retryAfter.Remove(tile);
                while (_tiles.Count > 160)
                {
                    var oldest = _tiles.First();
                    _tiles.Remove(oldest.Key);
                    oldest.Value.Dispose();
                }
                InvalidateVisual();
            }
            else if (!cancellationToken.IsCancellationRequested)
            {
                _retryAfter[tile] = DateTimeOffset.UtcNow.AddMinutes(1);
                SetAndRaise(TilesUnavailableProperty, ref _tilesUnavailable, true);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException)
        {
            _retryAfter[tile] = DateTimeOffset.UtcNow.AddMinutes(1);
            SetAndRaise(TilesUnavailableProperty, ref _tilesUnavailable, true);
        }
        finally
        {
            _pending.Remove(tile);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _requests = new CancellationTokenSource();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _requests?.Cancel();
        _requests?.Dispose();
        _requests = null;
        foreach (var image in _tiles.Values)
        {
            image.Dispose();
        }
        _tiles.Clear();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (_points.Count > 0 && e.Delta.Y != 0)
        {
            ZoomBy(Math.Sign(e.Delta.Y), e.GetPosition(this));
            e.Handled = true;
        }
        base.OnPointerWheelChanged(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _points.Count == 0)
        {
            return;
        }
        if (e.Key is Key.Add or Key.OemPlus or Key.Subtract or Key.OemMinus)
        {
            ZoomBy(e.Key is Key.Add or Key.OemPlus ? 1 : -1);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Home)
        {
            FitPoints();
            e.Handled = true;
            return;
        }
        var delta = e.Key switch
        {
            Key.Left => new Vector(-50, 0),
            Key.Right => new Vector(50, 0),
            Key.Up => new Vector(0, -50),
            Key.Down => new Vector(0, 50),
            _ => default,
        };
        if (delta != default)
        {
            _center = ClampCenter(_center + delta / (TileSize * (1 << _zoom)));
            InvalidateVisual();
            e.Handled = true;
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_points.Count == 0 || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }
        Focus();
        _dragStart = e.GetPosition(this);
        _dragCenter = _center;
        _dragged = false;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragStart is not { } start)
        {
            return;
        }
        var delta = e.GetPosition(this) - start;
        _dragged |= Math.Abs(delta.X) + Math.Abs(delta.Y) > 4;
        if (_dragged)
        {
            var scale = TileSize * (1 << _zoom);
            _center = ClampCenter(new Point(_dragCenter.X - delta.X / scale, _dragCenter.Y - delta.Y / scale));
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragStart is null)
        {
            return;
        }
        if (!_dragged)
        {
            var target = e.GetPosition(this);
            _selected = -1;
            for (var i = _points.Count - 1; i >= 0; i--)
            {
                var distance = ScreenPosition(_points[i]) - target;
                if (Math.Abs(distance.X) <= 13 && Math.Abs(distance.Y) <= 13)
                {
                    _selected = i;
                    break;
                }
            }
            LocationSelected?.Invoke(_selected < 0 ? null : _points[_selected]);
        }
        e.Pointer.Capture(null);
        _dragStart = null;
        InvalidateVisual();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        _dragStart = null;
        InvalidateVisual();
        base.OnPointerCaptureLost(e);
    }

    private void ZoomBy(int steps, Point focus)
    {
        var next = Math.Clamp(_zoom + steps, MinimumZoom, MaximumZoom);
        if (next == _zoom || _points.Count == 0)
        {
            return;
        }
        var offset = focus - new Point(Bounds.Width / 2, Bounds.Height / 2);
        var factor = 1d / (TileSize * (1 << _zoom)) - 1d / (TileSize * (1 << next));
        _center = ClampCenter(_center + offset * factor);
        _zoom = next;
        InvalidateVisual();
    }

    private void CenterOnPoints()
    {
        _fitRequested = false;
        var points = _points.Select(point => Project((double)point.Latitude!.Value, (double)point.Longitude!.Value)).ToArray();
        var minX = points.Min(point => point.X);
        var maxX = points.Max(point => point.X);
        var minY = points.Min(point => point.Y);
        var maxY = points.Max(point => point.Y);
        _center = new Point((minX + maxX) / 2, (minY + maxY) / 2);
        _zoom = 15;
        while (_zoom > MinimumZoom && ((maxX - minX) * TileSize * (1 << _zoom) > Bounds.Width - 64
            || (maxY - minY) * TileSize * (1 << _zoom) > Bounds.Height - 64))
        {
            _zoom--;
        }
    }

    internal static Point Project(double latitude, double longitude)
    {
        var radians = Math.Clamp(latitude, -85.05112878, 85.05112878) * Math.PI / 180;
        return new Point((longitude + 180) / 360, (1 - Math.Asinh(Math.Tan(radians)) / Math.PI) / 2);
    }

    private Point ScreenPosition(IMapLocation point)
        => ScreenPosition(Project((double)point.Latitude!.Value, (double)point.Longitude!.Value));

    private Point ScreenPosition(Point world)
    {
        var scale = TileSize * (1 << _zoom);
        var dx = world.X - _center.X;
        dx -= Math.Round(dx);
        return new Point(Bounds.Width / 2 + dx * scale, Bounds.Height / 2 + (world.Y - _center.Y) * scale);
    }

    private static Point ClampCenter(Point point) => new(point.X - Math.Floor(point.X), Math.Clamp(point.Y, 0, 1));

    private static FormattedText Label(string text, IBrush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, LabelTypeface, 13, brush);

    private readonly record struct Tile(int Zoom, int X, int Y);

    private sealed class MapAutomationPeer(MapViewport owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
        protected override string GetClassNameCore() => nameof(MapViewport);
    }
}

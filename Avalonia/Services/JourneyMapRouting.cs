using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using TripPlanner.Avalonia.Controls;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.Services;

internal sealed record MapRouteSegment(IMapLocation Start, IMapLocation End, string Mode, Point[] Path,
    double Meters, double Seconds, bool Routed = false)
{
    public bool CanFollowRoads => Meters > 0 && Mode is "walk" or "car";
}

internal static class JourneyMapRouting
{
    internal static IReadOnlyList<MapRouteSegment> Estimate(IReadOnlyList<IMapLocation> points)
    {
        var segments = new List<MapRouteSegment>(Math.Max(0, points.Count - 1));
        for (var i = 1; i < points.Count; i++)
        {
            var start = points[i - 1];
            var end = points[i];
            var meters = Distance(start, end);
            var mode = end.TransportMode ?? start.TransportMode ?? (meters <= 5000 ? "walk" : "car");
            var speed = mode switch
            {
                "walk" => 4.5, "car" => 50, "bus" => 35, "rail" => 85, "metro" => 28, "flight" => 740,
                "sea" => 32, _ => 25,
            };
            segments.Add(new(start, end, mode,
                [MapViewport.Project((double)start.Latitude!.Value, (double)start.Longitude!.Value),
                 MapViewport.Project((double)end.Latitude!.Value, (double)end.Longitude!.Value)],
                meters, meters * 3.6 / speed));
        }
        return segments;
    }

    internal static Task<IReadOnlyList<MapRouteSegment>> CalculateAsync(IReadOnlyList<MapRouteSegment> segments,
        CancellationToken cancellationToken) => CalculateAsync(segments, RoadRouting.GetAsync, cancellationToken);

    internal static async Task<IReadOnlyList<MapRouteSegment>> CalculateAsync(IReadOnlyList<MapRouteSegment> segments,
        Func<IReadOnlyList<IMapLocation>, bool, CancellationToken, Task<(Point[] Path, double Meters, double Seconds)>> roadRoute,
        CancellationToken cancellationToken)
    {
        var resolved = segments.ToArray();
        for (var index = 0; index < resolved.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var segment = resolved[index];
            if (!segment.CanFollowRoads || segment.Routed)
            {
                continue;
            }

            try
            {
                var result = await roadRoute([segment.Start, segment.End], segment.Mode == "walk", cancellationToken);
                resolved[index] = segment with { Path = result.Path, Meters = result.Meters, Seconds = result.Seconds, Routed = true };
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested
                && error is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException)
            {
                // Зберігаємо орієнтовну геометрію цієї ділянки й продовжуємо розрахунок інших.
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return resolved;
    }

    private static double Distance(IMapLocation from, IMapLocation to)
    {
        const double radians = Math.PI / 180;
        var fromLatitude = (double)from.Latitude!.Value * radians;
        var toLatitude = (double)to.Latitude!.Value * radians;
        var longitudeDelta = (double)(to.Longitude!.Value - from.Longitude!.Value) * radians;
        var part = Math.Pow(Math.Sin((toLatitude - fromLatitude) / 2), 2)
            + Math.Cos(fromLatitude) * Math.Cos(toLatitude) * Math.Pow(Math.Sin(longitudeDelta / 2), 2);
        return 12_742_000 * Math.Asin(Math.Sqrt(Math.Clamp(part, 0, 1)));
    }
}

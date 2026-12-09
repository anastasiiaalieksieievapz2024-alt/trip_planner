using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;
using Xunit;

namespace TripPlanner.Avalonia.Tests;

public sealed class JourneyMapRoutingTests
{
    [Fact]
    public async Task MixedRouteUsesEachLegsModeAndKeepsUnaffectedRoadGeometry()
    {
        IMapLocation[] points =
        [
            new Stop(49.83m, 24.02m, null),
            new Stop(49.85m, 24.03m, "walk"),
            new Stop(49.87m, 24.05m, "car"),
            new Stop(50.45m, 30.52m, "rail"),
        ];
        var segments = JourneyMapRouting.Estimate(points);
        var requestedModes = new List<bool>();
        var result = await JourneyMapRouting.CalculateAsync(segments, (_, walking, _) =>
        {
            requestedModes.Add(walking);
            return walking
                ? Task.FromResult((new[] { new Point(0.55, 0.34), new Point(0.56, 0.35), new Point(0.57, 0.36) }, 2500d, 1200d))
                : Task.FromException<(Point[], double, double)>(new HttpRequestException());
        }, CancellationToken.None);

        Assert.Equal([true, false], requestedModes);
        Assert.Equal(["walk", "car", "rail"], System.Linq.Enumerable.Select(result, segment => segment.Mode));
        Assert.True(result[0].Routed);
        Assert.Equal(3, result[0].Path.Length);
        Assert.False(result[1].Routed);
        Assert.False(result[2].Routed);
        Assert.Equal(2, result[2].Path.Length);
    }

    [Fact]
    public void RoutesWithoutTransportUseAWalkForShortLegsAndCarForLongerLegs()
    {
        var result = JourneyMapRouting.Estimate(
        [
            new Stop(49.83m, 24.02m, null),
            new Stop(49.84m, 24.03m, null),
            new Stop(50.45m, 30.52m, null),
        ]);
        Assert.Equal("walk", result[0].Mode);
        Assert.Equal("car", result[1].Mode);
    }

    private sealed record Stop(decimal? Latitude, decimal? Longitude, string? TransportMode) : IMapLocation
    {
        public string MapTitle => "Точка";
    }
}

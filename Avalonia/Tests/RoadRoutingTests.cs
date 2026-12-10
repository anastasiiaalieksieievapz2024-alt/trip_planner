using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Controls;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;
using Xunit;

namespace TripPlanner.Avalonia.Tests;

public sealed class RoadRoutingTests
{
    [Fact]
    public async Task RoadGeometryUsesProviderVerticesBetweenTheTwoStops()
    {
        using var handler = new Router();
        using var http = new HttpClient(handler);
        IMapLocation[] stops =
        [
            new RoutePoint("Вокзал", "", 49.8391m, 24.0027m),
            new RoutePoint("Площа Ринок", "", 49.8417m, 24.0316m),
        ];

        var result = await RoadRouting.RequestAsync(http, new Uri("https://routing.example/routed-foot/"),
            stops, CancellationToken.None);

        Assert.Equal(3, result.Path.Length);
        Assert.Equal(MapViewport.Project(49.848, 24.015), result.Path[1]);
        Assert.Equal(2400, result.Meters);
        Assert.Equal(1600, result.Seconds);
        Assert.Equal("/routed-foot/route/v1/driving/24.0027,49.8391;24.0316,49.8417", handler.Path);
    }

    [Theory]
    [InlineData(true, "hiking-beta")]
    [InlineData(false, "car-fast")]
    public async Task BRouterSupportsBothProfilesAndReturnsTheRoadShape(bool walking, string profile)
    {
        using var handler = new BRouterStub();
        using var http = new HttpClient(handler);
        IMapLocation[] stops =
        [
            new RoutePoint("Вокзал", "", 49.8391m, 24.0027m),
            new RoutePoint("Площа Ринок", "", 49.8417m, 24.0316m),
        ];

        var result = await RoadRouting.RequestBRouterAsync(http, new Uri("https://routing.example/brouter"),
            stops, walking, CancellationToken.None);

        Assert.Equal(3, result.Path.Length);
        Assert.Equal(MapViewport.Project(49.848, 24.015), result.Path[1]);
        Assert.Equal(2796, result.Meters);
        Assert.Equal(1949, result.Seconds);
        Assert.Contains($"profile={profile}", handler.Url!.Query);
        Assert.Contains("24.0027,49.8391|24.0316,49.8417", Uri.UnescapeDataString(handler.Url.Query));
    }

    private sealed class Router : HttpMessageHandler
    {
        public string? Path { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Path = request.RequestUri!.AbsolutePath;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"code":"Ok","routes":[{"distance":2400,"duration":1600,"geometry":
                    {"type":"LineString","coordinates":[[24.0027,49.8391],[24.015,49.848],[24.0316,49.8417]]}}]}
                    """, Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class BRouterStub : HttpMessageHandler
    {
        public Uri? Url { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Url = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"type":"FeatureCollection","features":[
                    {"geometry":{"type":"Point","coordinates":[24.0027,49.8391]},"properties":{}},
                    {"geometry":{"type":"LineString","coordinates":[[24.0027,49.8391,300],[24.015,49.848,295],[24.0316,49.8417,290]]},
                     "properties":{"track-length":"2796","total-time":"1949"}}]}
                    """, Encoding.UTF8, "application/geo+json"),
            });
        }
    }
}

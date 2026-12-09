using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;
using Xunit;

namespace TripPlanner.Avalonia.Tests;

public sealed class TravelApiTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RouteEditingRequiresItineraryPermission(bool hasPermission)
    {
        var point = new ApiPoint(4, 1, "Зупинка", "Опис", new DateTime(2027, 1, 16, 12, 0, 0),
            new DateTime(2027, 1, 16, 13, 0, 0), "Адреса", 49.8m, 24m);
        var route = new ApiRoute(1, 10, "Маршрут", "Опис", false, [point], null);
        using var handler = new WorkspaceHandler(route);
        using var http = new HttpClient(handler);
        var settings = new TravelSettings(new Uri("https://auth.example/"), "test", "test",
            new Uri("https://api.example/api/"));
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(hasPermission
            ? """{"permissions":["read:itinerary"]}"""
            : """{"permissions":["read:routes"]}""")).TrimEnd('=');
        var api = new TravelApi(http, settings, $"header.{payload}.signature");

        var workspace = await api.LoadAsync(CancellationToken.None);
        var loaded = Assert.Single(workspace.Routes);
        var selected = Assert.Single(loaded.Points);
        var edited = new RoutePoint("Оновлена зупинка", "Нова адреса", point.Latitude, point.Longitude);

        Assert.Equal(hasPermission, loaded.CanEditPoints);
        if (!hasPermission)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                api.SavePointAsync(loaded, selected, edited, CancellationToken.None));
            Assert.Null(handler.Saved);
            return;
        }

        var saved = await api.SavePointAsync(loaded, selected, edited, CancellationToken.None);

        Assert.Equal(edited.Name, Assert.Single(saved.Points).Name);
        var writtenPoint = Assert.Single(handler.Saved!.Points!);
        Assert.Equal(point with { Title = edited.Name, Address = edited.Address }, writtenPoint);
    }

    private sealed class WorkspaceHandler(ApiRoute route) : HttpMessageHandler
    {
        public ApiRouteUpdate? Saved { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Put)
            {
                Assert.Equal("/api/routes/1", path);
                Saved = await request.Content!.ReadFromJsonAsync<ApiRouteUpdate>(cancellationToken);
                return Json(route with { Points = Saved!.Points! });
            }

            return path switch
            {
                "/api/test/protected" => Json(new ApiAccount(10)),
                "/api/routes" => Json(new[] { route }),
                "/api/routes/1" => Json(route),
                "/api/trips" => Json(new ApiPage<ApiTrip>([], 0)),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound),
            };
        }

        private static HttpResponseMessage Json<T>(T body) => new(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(body),
        };
    }
}

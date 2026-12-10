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
    [Fact]
    public async Task SavingToMyRoutesCreatesANamedCopyWithItsPoints()
    {
        var point = new ApiPoint(4, 1, "Зупинка", "Опис точки", new DateTime(2027, 1, 16, 12, 0, 0),
            new DateTime(2027, 1, 16, 13, 0, 0), "Адреса", 49.8m, 24m);
        var source = new ApiRoute(1, 20, "Карпати", "Опис маршруту", true, [point], null);
        var existing = source with { RouteId = 2, OwnerId = 10, Name = "Карпати (МІЙ)", IsShared = false };
        using var handler = new WorkspaceHandler(source, existing);
        using var http = new HttpClient(handler);
        var settings = new TravelSettings(new Uri("https://auth.example/"), "test", "test", new Uri("https://api.example/api/"));
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"permissions":["read:itinerary"]}""")).TrimEnd('=');
        var api = new TravelApi(http, settings, $"header.{payload}.signature");

        var copyId = await api.SaveToMyRoutesAsync(source.RouteId);

        Assert.Equal(3, copyId);
        Assert.Equal("Карпати (мій 2)", handler.Created!.Name);
        Assert.Equal(source.Description, handler.Created.Description);
        Assert.Equal(point, Assert.Single(handler.Created.Points!));
        Assert.Null(handler.Saved);
    }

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

    private sealed class WorkspaceHandler(ApiRoute route, ApiRoute? existing = null) : HttpMessageHandler
    {
        public ApiRouteUpdate? Saved { get; private set; }
        public ApiRouteUpdate? Created { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Post)
            {
                Assert.Equal("/api/routes", path);
                Created = await request.Content!.ReadFromJsonAsync<ApiRouteUpdate>(cancellationToken);
                return Json(route with { RouteId = 3, OwnerId = 10, Name = Created!.Name, IsShared = false });
            }
            if (request.Method == HttpMethod.Put)
            {
                Assert.Equal("/api/routes/1", path);
                Saved = await request.Content!.ReadFromJsonAsync<ApiRouteUpdate>(cancellationToken);
                return Json(route with { Points = Saved!.Points! });
            }

            return path switch
            {
                "/api/test/protected" => Json(new ApiAccount(10)),
                "/api/routes" => Json(existing is null ? [route] : new[] { route, existing }),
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

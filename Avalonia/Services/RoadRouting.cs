using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using TripPlanner.Avalonia.Controls;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.Services;

internal static class RoadRouting
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private static readonly SemaphoreSlim Gate = new(1);
    private static readonly Uri BRouterEndpoint = new("https://brouter.de/brouter");
    private static DateTimeOffset _nextRequest;

    static RoadRouting() => Http.DefaultRequestHeaders.UserAgent.ParseAdd(
        "TripPlanner-Avalonia/1.0 (+https://github.com/anastasiiaalieksieievapz2024-alt/trip_planner)");

    internal static async Task<(Point[] Path, double Meters, double Seconds)> GetAsync(
        IReadOnlyList<IMapLocation> points, bool walking, CancellationToken cancellationToken)
    {
        var endpoint = ResolveEndpoint(walking);
        var hasCustomEndpoint = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(EndpointVariable(walking)));
        const int batchSize = 50;
        var shape = new List<Point>();
        var distance = 0d;
        var time = 0d;
        await Gate.WaitAsync(cancellationToken);
        try
        {
            for (var offset = 0; offset < points.Count - 1; offset += batchSize - 1)
            {
                var batch = points.Skip(offset).Take(batchSize).ToArray();
                var segment = await RouteBatchAsync(endpoint, hasCustomEndpoint, batch, walking, cancellationToken);
                shape.AddRange(shape.Count > 0 && shape[^1] == segment.Path[0] ? segment.Path.Skip(1) : segment.Path);
                distance += segment.Meters;
                time += segment.Seconds;
            }
            return (shape.ToArray(), distance, time);
        }
        finally
        {
            Gate.Release();
        }
    }

    private static async Task<(Point[] Path, double Meters, double Seconds)> RouteBatchAsync(
        Uri osrm, bool custom, IReadOnlyList<IMapLocation> points, bool walking, CancellationToken cancellationToken)
    {
        await WaitForSlotAsync(cancellationToken);
        if (custom)
        {
            return await RequestAsync(Http, osrm, points, cancellationToken);
        }

        try
        {
            return await RequestBRouterAsync(Http, BRouterEndpoint, points, walking, cancellationToken);
        }
        catch (HttpRequestException error) when (error.StatusCode == System.Net.HttpStatusCode.BadRequest)
        {
            var message = walking ? "Між вибраними точками не знайдено пішого шляху."
                : "Між вибраними точками не знайдено автомобільного шляху. Спробуйте піший режим або виберіть точки поблизу проїжджої дороги.";
            throw new InvalidOperationException(message, error);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested
            && error is HttpRequestException or JsonException or InvalidOperationException or OperationCanceledException)
        {
            await WaitForSlotAsync(cancellationToken);
            return await RequestAsync(Http, osrm, points, cancellationToken);
        }
    }

    private static async Task WaitForSlotAsync(CancellationToken cancellationToken)
    {
        var delay = _nextRequest - DateTimeOffset.UtcNow;
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, cancellationToken);
        }
        _nextRequest = DateTimeOffset.UtcNow.AddSeconds(1);
    }

    internal static Uri ResolveEndpoint(bool walking)
    {
        var profile = walking ? "foot" : "car";
        var variable = EndpointVariable(walking);
        var configured = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrWhiteSpace(configured))
        {
            configured = $"https://routing.openstreetmap.de/routed-{profile}/";
        }
        if (!Uri.TryCreate(configured.TrimEnd('/') + "/", UriKind.Absolute, out var endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttps && (endpoint.Scheme != Uri.UriSchemeHttp || !endpoint.IsLoopback))
            || endpoint.Query.Length > 0 || endpoint.Fragment.Length > 0 || endpoint.UserInfo.Length > 0)
        {
            throw new InvalidOperationException($"Перевірте адресу сервісу в {variable}.");
        }
        return endpoint;
    }

    private static string EndpointVariable(bool walking) =>
        walking ? "TRIPPLANNER_OSRM_FOOT_URL" : "TRIPPLANNER_OSRM_CAR_URL";

    internal static async Task<(Point[] Path, double Meters, double Seconds)> RequestBRouterAsync(
        HttpClient client, Uri endpoint, IReadOnlyList<IMapLocation> points, bool walking, CancellationToken cancellationToken)
    {
        var coordinates = string.Join('|', points.Select(point =>
            string.Create(CultureInfo.InvariantCulture, $"{point.Longitude},{point.Latitude}")));
        var profile = walking ? "hiking-beta" : "car-fast";
        var url = new UriBuilder(endpoint)
        {
            Query = $"lonlats={Uri.EscapeDataString(coordinates)}&profile={profile}&alternativeidx=0&format=geojson",
        }.Uri;
        var response = await client.GetFromJsonAsync<BRouterResponse>(url, cancellationToken);
        var track = response?.Features?.FirstOrDefault(feature =>
            feature?.Geometry?.Type == "LineString" && feature.Properties is not null);
        if (track?.Geometry?.Coordinates is not { ValueKind: JsonValueKind.Array } coordinatesFromServer
            || track.Properties is not { } values)
        {
            throw new InvalidOperationException("BRouter не повернув геометрію маршруту.");
        }

        var path = ProjectLine(coordinatesFromServer.Deserialize<double[][]>() ?? []);
        if (path.Length < 2 || !double.IsFinite(values.Distance) || !double.IsFinite(values.Duration)
            || values.Distance < 0 || values.Duration < 0)
        {
            throw new InvalidOperationException("BRouter повернув некоректну геометрію маршруту.");
        }
        return (path, values.Distance, values.Duration);
    }

    internal static async Task<(Point[] Path, double Meters, double Seconds)> RequestAsync(
        HttpClient client, Uri endpoint, IReadOnlyList<IMapLocation> points, CancellationToken cancellationToken)
    {
        var coordinates = string.Join(';', points.Select(point =>
            string.Create(CultureInfo.InvariantCulture, $"{point.Longitude},{point.Latitude}")));
        var url = new Uri(endpoint, $"route/v1/driving/{coordinates}?overview=full&geometries=geojson");
        var response = await client.GetFromJsonAsync<Response>(url, cancellationToken);
        var route = response?.Code == "Ok" ? response.Routes?.FirstOrDefault() : null;
        if (route?.Geometry?.Coordinates is not { Length: > 1 } line)
        {
            throw new InvalidOperationException("Сервіс не повернув геометрію маршруту.");
        }

        var shape = ProjectLine(line);
        if (shape.Length < 2)
        {
            throw new InvalidOperationException("Геометрія маршруту некоректна.");
        }
        return (shape, route.Distance, route.Duration);
    }

    private static Point[] ProjectLine(IEnumerable<double[]> coordinates) => coordinates
        .Where(coordinate => coordinate is { Length: >= 2 } && coordinate[0] is >= -180 and <= 180
            && coordinate[1] is >= -90 and <= 90)
        .Select(coordinate => MapViewport.Project(coordinate[1], coordinate[0])).ToArray();

    private sealed record Response(string? Code, Route[]? Routes);
    private sealed record Route(double Distance, double Duration, Geometry? Geometry);
    private sealed record Geometry(double[][] Coordinates, string? Type = null);
    private sealed record BRouterResponse(BRouterFeature[]? Features);
    private sealed record BRouterFeature(BRouterGeometry? Geometry, BRouterValues? Properties);
    private sealed record BRouterGeometry(string? Type, JsonElement Coordinates);
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    private sealed record BRouterValues(
        [property: JsonPropertyName("track-length")] double Distance,
        [property: JsonPropertyName("total-time")] double Duration);
}

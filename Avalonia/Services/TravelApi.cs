using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.Services;

internal sealed partial class TravelApi(HttpClient http, TravelSettings settings, string accessToken)
{
    private const int ActivityTypeId = 4;
    public int? AccountId { get; private set; }
    public string? AccountSubject { get; private set; }

    public async Task<TravelWorkspace> LoadAsync(CancellationToken cancellationToken)
    {
        var accountTask = GetAsync<ApiAccount>("test/protected", cancellationToken);
        var routesTask = GetAsync<ApiRoute[]>("routes", cancellationToken);
        var tripsTask = ReadPagesAsync<ApiTrip>("trips", cancellationToken);
        await Task.WhenAll(accountTask, routesTask, tripsTask);

        var account = await accountTask;
        AccountId = account.PlannerUserId;
        AccountSubject = account.UserId;
        var canReadPoints = CanReadItinerary();
        var tripDtos = await tripsTask;
        var collaborators = tripDtos.Where(trip => trip.CanCollaborate || trip.CanManage)
            .Select(trip => trip.TripId).ToHashSet();
        var routes = (await routesTask).Select(route => ToRoute(route, account.PlannerUserId, canReadPoints,
            route.TripId is { } id && collaborators.Contains(id))).ToArray();
        var routesById = routes.ToDictionary(route => route.Id);
        var trips = tripDtos.Select(trip => ToTrip(trip,
            trip.RouteId is { } id ? routesById.GetValueOrDefault(id) : null)).ToArray();
        return new(routes, trips);
    }

    private static Trip ToTrip(ApiTrip trip, TravelRoute? route) =>
        new(trip.TripName, trip.Destination, route, [])
        {
            Id = trip.TripId,
            RouteName = route?.Name ?? (trip.RouteId is not null ? "Маршрут поїздки" : "Без маршруту"),
            Period = $"{trip.StartDate:dd.MM.yyyy} – {trip.EndDate:dd.MM.yyyy}",
            Description = trip.Description ?? "",
            CoverPath = trip.CoverUrl ?? "/images/travel-05.jpg",
            ApiData = trip,
        };

    public async Task<IReadOnlyList<TripEvent>> LoadEventsAsync(int tripId, CancellationToken cancellationToken) =>
        (await ReadPagesAsync<ApiEvent>($"trips/{tripId}/itinerary", cancellationToken))
            .Select(item => new TripEvent(item.Title, item.StartDateTime, item.Address ?? "Адресу не вказано",
                item.Latitude, item.Longitude) { ApiData = item })
            .ToArray();

    public async Task<TravelRoute> SavePointAsync(TravelRoute route, RoutePoint? previous, RoutePoint? edited,
        CancellationToken cancellationToken)
    {
        if (!route.CanEditPoints || !CanReadItinerary())
        {
            throw new InvalidOperationException("Недостатньо прав для редагування точок.");
        }
        var latest = await GetAsync<ApiRoute>($"routes/{route.Id}", cancellationToken);
        var points = latest.Points.OrderBy(point => point.Sequence).ToList();
        if (previous is not null)
        {
            var index = points.FindIndex(point => point == previous.ApiData);
            if (index < 0)
            {
                throw new InvalidOperationException("Точка більше не доступна. Оновіть список маршрутів.");
            }
            if (edited is null)
            {
                points.RemoveAt(index);
            }
            else
            {
                points[index] = points[index] with
                {
                    Title = edited.Name, Address = edited.Address,
                    Latitude = edited.Latitude, Longitude = edited.Longitude,
                    ItineraryItemTypeId = edited.ApiData?.ItineraryItemTypeId ?? points[index].ItineraryItemTypeId,
                    Description = edited.ApiData is { } editedData ? editedData.Description : points[index].Description,
                    StartDateTime = edited.ApiData?.StartDateTime ?? points[index].StartDateTime,
                    EndDateTime = edited.ApiData?.EndDateTime ?? points[index].EndDateTime,
                };
            }
        }
        else if (edited is not null)
        {
            var sequence = points.Count == 0 ? 0 : points.Max(point => point.Sequence) + 1;
            var start = points.Count == 0 ? DateTime.Now.Date.AddHours(9) : points.Max(point => point.EndDateTime);
            points.Add(new(edited.ApiData?.ItineraryItemTypeId ?? ActivityTypeId, sequence, edited.Name,
                edited.ApiData?.Description, edited.ApiData?.StartDateTime ?? start,
                edited.ApiData?.EndDateTime ?? start.AddHours(1), edited.Address, edited.Latitude, edited.Longitude));
        }

        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(settings.ApiBase, $"routes/{route.Id}"))
        {
            Content = JsonContent.Create(new ApiRouteUpdate(latest.Name, latest.Description, points)),
        };
        var saved = await SendAsync<ApiRoute>(request, cancellationToken);
        return ToRoute(saved, latest.OwnerId, true);
    }

    private bool CanReadItinerary() => Allows("read:itinerary");

    public bool Allows(string permission)
    {
        // API перевіряє токен доступу. Клієнт читає його твердження для перевірки доступності дій.
        var segments = accessToken.Split('.');
        if (segments.Length != 3)
        {
            return false;
        }
        try
        {
            var payload = segments[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight((payload.Length + 3) / 4 * 4, '=');
            using var json = JsonDocument.Parse(Convert.FromBase64String(payload));
            var claims = json.RootElement;
            return (claims.TryGetProperty("permissions", out var permissions)
                    && permissions.ValueKind == JsonValueKind.Array
                    && permissions.EnumerateArray().Any(value => value.ValueKind == JsonValueKind.String
                        && value.GetString() == permission))
                || (claims.TryGetProperty("scope", out var scope) && scope.ValueKind == JsonValueKind.String
                    && scope.GetString()!.Split(' ').Contains(permission));
        }
        catch (Exception error) when (error is FormatException or JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    private static TravelRoute ToRoute(ApiRoute route, int? accountId, bool canReadPoints, bool canCollaborate = false) =>
        new(route.Name, route.Description ?? "", new(route.Points.OrderBy(point => point.Sequence)
            .Select(point => new RoutePoint(point.Title, point.Address ?? "", point.Latitude, point.Longitude)
                { ApiData = point })))
        {
            Id = route.RouteId,
            TripId = route.TripId,
            OwnsRoute = route.OwnerId == accountId,
            CanEditDetails = route.OwnerId == accountId || canCollaborate,
            IsShared = route.IsShared,
            CanEditPoints = canReadPoints && route.TripId is null && route.OwnerId == accountId,
            Visibility = route.IsShared ? "Спільний" : "Приватний",
        };

    private async Task<List<T>> ReadPagesAsync<T>(string path, CancellationToken cancellationToken)
    {
        var items = new List<T>();
        for (var page = 1; ; page++)
        {
            var result = await GetAsync<ApiPage<T>>($"{path}?page={page}&pageSize=100", cancellationToken);
            items.AddRange(result.Items);
            if (page >= result.TotalPages)
            {
                return items;
            }
        }
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(settings.ApiBase, path));
        return await SendAsync<T>(request, cancellationToken);
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
            ?? throw new InvalidOperationException("Web API повернув порожню відповідь.");
    }
}

internal sealed record TravelWorkspace(IReadOnlyList<TravelRoute> Routes, IReadOnlyList<Trip> Trips);

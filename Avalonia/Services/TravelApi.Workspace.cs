using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Models;

namespace TripPlanner.Avalonia.Services;

internal sealed partial class TravelApi
{
    public Task<ApiTripCategory[]> CategoriesAsync() => GetAsync<ApiTripCategory[]>("trips/categories", CancellationToken.None);

    public Task<ApiRoute> ReadRouteAsync(int id, CancellationToken cancellationToken) =>
        GetAsync<ApiRoute>($"routes/{id}", cancellationToken);

    public async Task<int> SaveTripAsync(int? id, ApiTripWrite trip) =>
        (await WriteAsync<ApiTrip>(id is null ? HttpMethod.Post : HttpMethod.Put,
            id is null ? "trips" : $"trips/{id}", trip)).TripId;

    public Task DeleteTripAsync(int id) => ChangeAsync(HttpMethod.Delete, $"trips/{id}");
    public Task ImportTripsAsync() => ChangeAsync(HttpMethod.Post, "trips/demo", new { });

    public async Task<int> SaveRouteAsync(int? id, ApiRouteUpdate route) =>
        (await WriteAsync<ApiRoute>(id is null ? HttpMethod.Post : HttpMethod.Put,
            id is null ? "routes" : $"routes/{id}", route)).RouteId;

    public async Task<int> SaveToMyRoutesAsync(int sourceId)
    {
        if (!Allows("read:itinerary"))
        {
            throw new InvalidOperationException("Потрібен доступ до точок маршруту.");
        }

        var routes = await GetAsync<ApiRoute[]>("routes", CancellationToken.None);
        var source = routes.FirstOrDefault(route => route.RouteId == sourceId)
            ?? throw new InvalidOperationException("Маршрут більше не доступний. Оновіть список.");
        var names = routes.Select(route => route.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var baseName = source.Name.Trim();
        const int maxNameLength = 150;

        for (var number = 1; ; number++)
        {
            var suffix = number == 1 ? " (мій)" : $" (мій {number})";
            var length = Math.Min(baseName.Length, maxNameLength - suffix.Length);
            if (length > 0 && char.IsHighSurrogate(baseName[length - 1]))
            {
                length--;
            }

            var name = baseName[..length].TrimEnd() + suffix;
            if (!names.Contains(name))
            {
                return await SaveRouteAsync(null, new(name, source.Description, source.Points));
            }
        }
    }

    public Task DeleteRouteAsync(int id) => ChangeAsync(HttpMethod.Delete, $"routes/{id}");
    public Task ShareRouteAsync(int id, bool isShared) =>
        ChangeAsync(HttpMethod.Post, $"routes/{id}/share", new { isShared });

    public Task<List<ApiMember>> MembersAsync(int tripId) => ReadPagesAsync<ApiMember>($"trips/{tripId}/members", CancellationToken.None);
    public Task AddMemberAsync(int tripId, string email, string role) =>
        ChangeAsync(HttpMethod.Post, $"trips/{tripId}/members", new { email, role });
    public Task UpdateMemberAsync(int tripId, int userId, string role) =>
        ChangeAsync(HttpMethod.Put, $"trips/{tripId}/members/{userId}", new { role });
    public Task DeleteMemberAsync(int tripId, int userId) => ChangeAsync(HttpMethod.Delete, $"trips/{tripId}/members/{userId}");

    public Task<ApiDocument[]> DocumentsAsync(int tripId) => GetAsync<ApiDocument[]>($"trips/{tripId}/documents", CancellationToken.None);
    public Task SaveDocumentAsync(int tripId, int? id, object document) =>
        ChangeAsync(id is null ? HttpMethod.Post : HttpMethod.Put, id is null
            ? $"trips/{tripId}/documents" : $"trips/{tripId}/documents/{id}", document);
    public Task DeleteDocumentAsync(int tripId, int id) => ChangeAsync(HttpMethod.Delete, $"trips/{tripId}/documents/{id}");

    public Task SaveEventAsync(int tripId, int? id, ApiEventWrite item) =>
        ChangeAsync(id is null ? HttpMethod.Post : HttpMethod.Put, id is null
            ? $"trips/{tripId}/itinerary" : $"trips/{tripId}/itinerary/{id}", item);
    public Task<ApiEvent> EventAsync(int tripId, int id) =>
        GetAsync<ApiEvent>($"trips/{tripId}/itinerary/{id}", CancellationToken.None);
    public Task DeleteEventAsync(int tripId, int id) => ChangeAsync(HttpMethod.Delete, $"trips/{tripId}/itinerary/{id}");
    public Task DeleteBookingAsync(int tripId, int id) => ChangeAsync(HttpMethod.Delete, $"trips/{tripId}/bookings/{id}");

    public Task<ApiComment[]> CommentsAsync(string path) => GetAsync<ApiComment[]>(path, CancellationToken.None);
    public Task AddCommentAsync(string path, string content) => ChangeAsync(HttpMethod.Post, path, new { content });
    public Task EditCommentAsync(string id, string content) =>
        ChangeAsync(HttpMethod.Put, $"comments/{Uri.EscapeDataString(id)}", new { content });
    public Task DeleteCommentAsync(string id) => ChangeAsync(HttpMethod.Delete, $"comments/{Uri.EscapeDataString(id)}");

    public async Task<byte[]> FileAsync(int tripId, bool booking, int id)
    {
        using var request = Request(HttpMethod.Get, $"trips/{tripId}/{(booking ? "bookings" : "documents")}/{id}/file");
        using var response = await http.SendAsync(request);
        await EnsureSuccessAsync(response, CancellationToken.None);
        return await response.Content.ReadAsByteArrayAsync();
    }

    private async Task<T> WriteAsync<T>(HttpMethod method, string path, object body)
    {
        using var request = Request(method, path, body);
        return await SendAsync<T>(request, CancellationToken.None);
    }

    private async Task ChangeAsync(HttpMethod method, string path, object? body = null)
    {
        using var request = Request(method, path, body);
        using var response = await http.SendAsync(request);
        await EnsureSuccessAsync(response, CancellationToken.None);
    }

    private HttpRequestMessage Request(HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, new Uri(settings.ApiBase, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        return request;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var reason = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Сесія завершилася. Увійдіть знову.",
            HttpStatusCode.Forbidden => "Недостатньо дозволів для цієї дії.",
            HttpStatusCode.NotFound => "Запис недоступний або його вже видалено.",
            _ => $"Web API повернув помилку {(int)response.StatusCode}.",
        };
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity)
        {
            try
            {
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                if (json.RootElement.ValueKind == JsonValueKind.Object)
                {
                    if (json.RootElement.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var field in errors.EnumerateObject())
                        {
                            if (field.Value.ValueKind == JsonValueKind.Array && field.Value.GetArrayLength() > 0
                                && field.Value[0].ValueKind == JsonValueKind.String)
                            {
                                reason = field.Value[0].GetString() ?? reason;
                                break;
                            }
                        }
                    }
                    else if (json.RootElement.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
                    {
                        reason = message.GetString() ?? reason;
                    }
                }
            }
            catch (JsonException)
            {
                // Деякі кінцеві точки повертають код стану без структурованого опису помилки.
            }
        }
        throw new HttpRequestException(reason, null, response.StatusCode);
    }
}

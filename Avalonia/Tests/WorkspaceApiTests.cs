using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Models;
using TripPlanner.Avalonia.Services;
using Xunit;

namespace TripPlanner.Avalonia.Tests;

public sealed class WorkspaceApiTests
{
    [Fact]
    public async Task CollaborationWritesUseTheirResourcePathsAndJsonContracts()
    {
        using var handler = new Recorder();
        using var http = new HttpClient(handler);
        var api = Client(http);
        var days = new DateOnly(2027, 5, 4);
        var stops = new ApiEventWrite(4, "Екскурсія", null, days.ToDateTime(new TimeOnly(9, 0)),
            days.ToDateTime(new TimeOnly(10, 0)), null, 49.8m, 24m, null, null,
            new ApiBookingWrite(5, "AB-42", "Музей", "confirmed", 100, "UAH", null, "receipt.pdf", [1, 2, 3], false));

        await api.AddMemberAsync(7, "member@example.test", "Observer");
        await api.UpdateMemberAsync(7, 9, "Participant");
        await api.SaveDocumentAsync(7, 3, new { name = "Квиток", ready = true, fileContent = new byte[] { 4, 5 } });
        await api.SaveEventAsync(7, 11, stops);
        await api.AddCommentAsync("trips/7/itinerary/11/comments", "Підтверджую час");
        await api.EditCommentAsync("item-2", "Оновлений коментар");
        await api.DeleteCommentAsync("item-2");
        await api.DeleteBookingAsync(7, 5);

        Assert.Collection(handler.Requests,
            entry => { Assert.Equal(("POST", "/api/trips/7/members"), (entry.Method, entry.Path)); Assert.Equal("Observer", entry.Body.GetProperty("role").GetString()); },
            entry => Assert.Equal(("PUT", "/api/trips/7/members/9"), (entry.Method, entry.Path)),
            entry => { Assert.Equal(("PUT", "/api/trips/7/documents/3"), (entry.Method, entry.Path)); Assert.Equal("BAU=", entry.Body.GetProperty("fileContent").GetString()); },
            entry => { Assert.Equal(("PUT", "/api/trips/7/itinerary/11"), (entry.Method, entry.Path)); Assert.Equal(5, entry.Body.GetProperty("booking").GetProperty("bookingId").GetInt32()); },
            entry => Assert.Equal(("POST", "/api/trips/7/itinerary/11/comments"), (entry.Method, entry.Path)),
            entry => Assert.Equal(("PUT", "/api/comments/item-2"), (entry.Method, entry.Path)),
            entry => Assert.Equal(("DELETE", "/api/comments/item-2"), (entry.Method, entry.Path)),
            entry => Assert.Equal(("DELETE", "/api/trips/7/bookings/5"), (entry.Method, entry.Path)));
    }

    [Fact]
    public async Task ValidationErrorReturnsApiMessageToTheEditor()
    {
        using var handler = new Recorder(HttpStatusCode.UnprocessableEntity, """{"message":"Перевірте дати події."}""");
        using var http = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => Client(http).DeleteEventAsync(7, 11));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, error.StatusCode);
        Assert.Equal("Перевірте дати події.", error.Message);
    }

    private static TravelApi Client(HttpClient http) =>
        new(http, new TravelSettings(new Uri("https://auth.example/"), "test", "test", new Uri("https://api.example/api/")), "test-token");

    private sealed class Recorder(HttpStatusCode status = HttpStatusCode.NoContent, string? error = null) : HttpMessageHandler
    {
        public List<(string Method, string Path, JsonElement Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("test-token", request.Headers.Authorization?.Parameter);
            var body = default(JsonElement);
            if (request.Content is { } content)
            {
                using var json = JsonDocument.Parse(await content.ReadAsStringAsync(cancellationToken));
                body = json.RootElement.Clone();
            }
            Requests.Add((request.Method.Method, request.RequestUri!.AbsolutePath, body));
            return new HttpResponseMessage(status)
            {
                Content = error is null ? null : new StringContent(error, Encoding.UTF8, "application/json"),
            };
        }
    }
}

using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Web_API.Authorization;

internal sealed class PlannerOpenApiExamples : IOpenApiOperationTransformer
{
    private static readonly object Point = new
    {
        itineraryItemTypeId = 4, title = "Museum visit",
        startDateTime = "2027-06-02T10:00:00", endDateTime = "2027-06-02T11:00:00"
    };

    private static readonly object TripWrite = new
    {
        tripName = "Kyiv weekend", destination = "Kyiv", tripCategoryId = 1,
        startDate = "2027-06-01", endDate = "2027-06-03", isPublic = true
    };

    private static readonly object Trip = new
    {
        tripId = 21, tripName = "Kyiv weekend", destination = "Kyiv", tripCategoryId = 1,
        category = "City break", startDate = "2027-06-01", endDate = "2027-06-03",
        routeId = 12, sourceRouteId = 5, isPublic = true
    };

    private static readonly object Route = new
    {
        routeId = 12, ownerId = 1, name = "Kyiv walking route", description = "Museums and parks",
        isShared = true, tripId = 21, createdAt = "2027-05-01T12:30:00Z",
        points = new[] { new { routePointId = 32, sequence = 0, itineraryItemTypeId = 4, title = "Museum visit",
            startDateTime = "2027-06-02T10:00:00", endDateTime = "2027-06-02T11:00:00" } }
    };

    private static readonly object Itinerary = new
    {
        itemId = 32, type = "Activity", title = "Museum visit", startDateTime = "2027-06-02T10:00:00",
        endDateTime = "2027-06-02T11:00:00", bookings = Array.Empty<object>()
    };

    private static readonly object Member = new
    {
        userId = 2, fullName = "Demo participant", email = "participant@example.test", role = "Participant",
        joinedAt = "2027-05-01T12:30:00Z"
    };

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.Description.ActionDescriptor is not ControllerActionDescriptor action || action.ControllerName == "Test")
            return Task.CompletedTask;

        var name = action.ActionName;
        var path = context.Description.RelativePath ?? string.Empty;
        var isComment = path.Contains("/comments", StringComparison.Ordinal);
        var method = context.Description.HttpMethod;
        object? request = null;
        object? response = null;
        if (isComment)
        {
            if (method is "POST" or "PUT")
                request = new { content = "Let's meet at the main entrance." };

            object example = action.ControllerName switch
            {
                "TripComments" => new { commentId = "trip-7", tripCommentId = 7, tripId = 21, userId = 2,
                    author = "Demo participant", content = "Meet at the entrance.", createdAt = "2027-05-01T12:30:00Z", updatedAt = (string?)null },
                "Routes" when path.Contains("/points/", StringComparison.Ordinal) =>
                    new { commentId = "item-7", itineraryItemCommentId = 7, routeId = 5, routePointId = 4, userId = 2,
                        author = "Demo participant", content = "Meet at the entrance.", createdAt = "2027-05-01T12:30:00Z" },
                "Routes" => new { commentId = "route-7", routeCommentId = 7, tripId = 21, routeId = 12, userId = 2,
                    author = "Demo participant", content = "Meet at the entrance.", createdAt = "2027-05-01T12:30:00Z" },
                _ => new { commentId = "item-7", itineraryItemCommentId = 7, tripId = 21, routeId = 12,
                    itineraryItemId = 32, userId = 2, author = "Demo participant",
                    content = "Meet at the entrance.", createdAt = "2027-05-01T12:30:00Z" }
            };
            response = method == "GET" ? new[] { example } : example;
            operation.Summary ??= method switch
            {
                "GET" => "List comments on this resource",
                "POST" => "Add a comment to this resource",
                "PUT" => "Edit a comment as its author or trip owner",
                _ => "Delete a comment as its author or trip owner"
            };
        }
        else
        {
            (request, response) = action.ControllerName switch
            {
                "Trips" when name == "CreateTrip" => (new { routeId = 5, tripName = "Kyiv weekend",
                    destination = "Kyiv", tripCategoryId = 1, startDate = "2027-06-01", endDate = "2027-06-03", isPublic = true }, Trip),
                "Trips" when name == "UpdateTrip" => (TripWrite, Trip),
                "Trips" => (null, name == "GetTrips" ? Page(Trip) : Trip),
                "Routes" when name == "Share" => (new { }, new { routeId = 12, isShared = true, url = "/api/routes/12" }),
                "Routes" when name == "Create" => (new { name = "Kyiv walking route", points = new[] {
                    new { sequence = 0, itineraryItemTypeId = 4, title = "Museum visit",
                        startDateTime = "2027-06-02T10:00:00", endDateTime = "2027-06-02T11:00:00" } } }, Route),
                "Routes" when name == "Update" => (new { name = "Kyiv walking route", description = "Museums and parks" }, Route),
                "Routes" => (null, name == "List" ? new[] { Route } : Route),
                "TripMembers" => (method == "POST" ? new { userId = 2 } : null, method == "GET" ? Page(Member) : Member),
                "ItineraryItems" => (method is "POST" or "PUT" ? Point : null, name == "GetItems" ? Page(Itinerary) : Itinerary),
                _ => (null, null)
            };
        }

        if (request is not null && operation.RequestBody is OpenApiRequestBody body &&
            body.Content?.TryGetValue("application/json", out var requestMedia) == true)
            requestMedia.Example = JsonSerializer.SerializeToNode(request);

        if (response is not null && operation.Responses is { } responses)
        {
            foreach (var status in new[] { "200", "201" })
                if (responses.TryGetValue(status, out var result) && result is OpenApiResponse responseObject &&
                    responseObject.Content?.TryGetValue("application/json", out var responseMedia) == true)
                    responseMedia.Example = JsonSerializer.SerializeToNode(response);
        }

        operation.Responses ??= new OpenApiResponses();
        AddStatus(operation.Responses, "401", "A valid Bearer access token is required");
        AddStatus(operation.Responses, "403", "Missing permission, role, or local account");
        if (path.Contains('{'))
            AddStatus(operation.Responses, "404", "The resource is absent or outside the caller's visibility");
        if (method is "POST" or "PUT")
            AddStatus(operation.Responses, "400", "Invalid request body or field values");

        return Task.CompletedTask;
    }

    private static object Page(object item) => new
    {
        items = new[] { item }, page = 1, pageSize = 20, totalCount = 1, totalPages = 1
    };

    private static void AddStatus(OpenApiResponses responses, string code, string description)
    {
        if (!responses.ContainsKey(code))
            responses.Add(code, new OpenApiResponse { Description = description });
    }
}

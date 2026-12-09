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

    private static readonly object Template = new
    {
        routeId = 42, ownerId = 1, name = "Kyiv walking route", description = "Museums and parks",
        isShared = false, tripId = (int?)null, createdAt = "2027-05-01T12:30:00Z",
        points = new[] { new { routePointId = 45, sequence = 0, itineraryItemTypeId = 4, title = "Museum visit",
            startDateTime = "2027-06-02T10:00:00", endDateTime = "2027-06-02T11:00:00" } }
    };

    private static readonly object TripDocument = new
    {
        id = 7, name = "Підтвердження бронювання", category = "Бронювання", required = true,
        ready = true, expiresOn = "2027-06-03", fileName = "confirmation.txt"
    };

    private static readonly object TripDocumentWrite = new
    {
        name = "Підтвердження бронювання", category = "Бронювання", required = true,
        ready = true, expiresOn = "2027-06-03", fileName = "confirmation.txt", fileContent = "RGVtbyBmaWxl"
    };

    private static readonly object Member = new
    {
        userId = 2, fullName = "Demo participant", email = "participant@example.test", role = "Participant",
        joinedAt = "2027-05-01T12:30:00Z"
    };

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.Description.ActionDescriptor is not ControllerActionDescriptor action)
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
                "Trips" when name == "GetCategories" => (null, new[] { new { tripCategoryId = 1, name = "City break" } }),
                "Trips" => (null, name == "GetTrips" ? Page(Trip) : Trip),
                "DemoTrips" => (null, new { imported = 10 }),
                "Test" when name == "Public" => (null, "Цей ресурс доступний усім."),
                "Test" when name == "Protected" => (null, new { message = "Вхід підтверджено", userId = "auth0|example", plannerUserId = 2 }),
                "Test" when name == "RegisteredPlanner" => (null, new { message = "Токен має дозвіл read:trips.", subject = "auth0|example" }),
                "Routes" when name == "Share" => (new { }, new { routeId = 12, isShared = true, url = "/api/routes/12" }),
                "Routes" when name == "Create" => (new { name = "Kyiv walking route", points = new[] {
                    new { sequence = 0, itineraryItemTypeId = 4, title = "Museum visit",
                        startDateTime = "2027-06-02T10:00:00", endDateTime = "2027-06-02T11:00:00" } } }, Template),
                "Routes" when name == "Copy" => (null, Template),
                "Routes" when name == "Update" => (new { name = "Kyiv walking route", description = "Museums and parks" }, Route),
                "Routes" => (null, name == "List" ? new[] { Route } : Route),
                "TripMembers" when name == "UpdateRole" => (new { role = "Observer" }, null),
                "TripMembers" => (method == "POST" ? new { userId = 2 } : null, method == "GET" ? Page(Member) : Member),
                "TripDocuments" when name == "List" => (null, new[] { TripDocument }),
                "TripDocuments" when name is "Create" or "Update" => (TripDocumentWrite, TripDocument),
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
        DescribeLatestChecks(operation, action.ControllerName, name);
        if (action.ControllerName == "Test" && name == "Public")
            return Task.CompletedTask;

        AddStatus(operation.Responses, "401", "A valid Bearer access token is required");
        AddStatus(operation.Responses, "403", "Missing permission, role, or local account");
        if (path.Contains('{'))
            AddStatus(operation.Responses, "404", "The resource is absent or outside the caller's visibility");
        if (method is "POST" or "PUT")
            AddStatus(operation.Responses, "400", "Invalid request body or field values");

        return Task.CompletedTask;
    }

    private static void DescribeLatestChecks(OpenApiOperation operation, string controller, string action)
    {
        var description = (controller, action) switch
        {
            ("DemoTrips", "Import") => "Імпортує відсутні демо-подорожі до локального акаунта власника (200). На свіжій базі повертає imported = 10. Повторний запит після повного імпорту повертає imported = 0. Потрібні read:trips, create:trips і create:routes та прив’язаний акаунт (403 за відсутності передумови).",
            ("Routes", "Copy") => "Створює приватний шаблон із точками від імені поточного акаунта (201). Копія має новий routeId і власні точки. Перевірте, що зміни в копії зберігають початковий маршрут та його коментарі. Потрібні read:routes, read:itinerary і create:routes (403). Недоступний маршрут повертає 404.",
            ("TripMembers", "UpdateRole") => "Власник може змінити роль учасника на Participant або Observer (204). Observer може читати приватний маршрут, але редагування та доступ до вкладень обмежені. Спроба змінити роль власника повертає 403.",
            ("TripDocuments", "List") => "Власник та учасник із правом редагування бачать чекліст із готовністю й терміном дії (200). Переглядачеві повертається 403, а сторонньому для приватної поїздки — 404.",
            ("TripDocuments", "Create") => "Додає документ до чекліста (200). Файл можна передати в fileContent як Base64 з fileName. Після успіху використайте id з відповіді, щоб завантажити файл і звірити його вміст.",
            ("TripDocuments", "Update") => "Оновлює чекліст і готовність документа (200). Передайте новий fileContent для заміни вкладення або removeFile = true для видалення файла. Пропущений fileContent зберігає поточне вкладення.",
            ("TripDocuments", "Delete") => "Видаляє документ разом із вкладенням (204). Повторна спроба для цього ID повертає 404.",
            ("TripDocuments", "Download") => "Повертає вміст вкладення документа (200, application/octet-stream). Документ без файла повертає 404.",
            ("TripDocuments", "DownloadBooking") => "Повертає вкладене підтвердження бронювання (200, application/octet-stream). Для цього запиту потрібен bookingId із відповіді про подію маршруту. Бронювання без файла повертає 404.",
            ("TripDocuments", "DeleteBooking") => "Видаляє бронювання за bookingId (204). Подія маршруту зберігається. Повторний запит повертає 404.",
            _ => null
        };
        if (description is null)
            return;

        operation.Description = description;
        if (controller == "TripDocuments" && action is "Download" or "DownloadBooking" &&
            operation.Responses!.TryGetValue("200", out var response) && response is OpenApiResponse file &&
            file.Content?.TryGetValue("application/octet-stream", out var content) == true)
            content.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" };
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

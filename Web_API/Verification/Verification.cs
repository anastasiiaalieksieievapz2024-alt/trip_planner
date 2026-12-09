using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Kpz.Lab2.Data;
using Kpz.Lab2.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace TripPlanner.Verification;

internal static class Verification
{
    private const string Issuer = "https://trip-planner-verification.invalid/";
    private const string Audience = "trip-planner-verification";
    private static readonly string[] ReaderPermissions =
    [
        "read:routes", "share:routes", "read:trips", "read:itinerary", "read:comments",
        "create:comments", "update:comments", "delete:comments"
    ];

    public static async Task<int> Main(string[] args)
    {
        if (args.Length != 1 || !File.Exists(args[0]))
        {
            Console.Error.WriteLine("Provide the path to the Trip Planner Postman collection.");
            return 1;
        }

        var baseConnection = Environment.GetEnvironmentVariable("TRIP_PLANNER_TEST_SQL");
        if (string.IsNullOrWhiteSpace(baseConnection))
        {
            Console.Error.WriteLine("Set TRIP_PLANNER_TEST_SQL to a SQL Server connection with database creation access.");
            return 1;
        }

        Environment.SetEnvironmentVariable("ASPNETCORE_TEST_CONTENTROOT_WEB_API", Path.GetFullPath("Web_API"));
        Environment.SetEnvironmentVariable("Logging__LogLevel__Default", "Warning");

        var connection = new SqlConnectionStringBuilder(baseConnection)
        {
            InitialCatalog = $"TripPlannerVerification_{Guid.NewGuid():N}"
        };
        Environment.SetEnvironmentVariable("ConnectionStrings__KpzDb", connection.ConnectionString);
        Environment.SetEnvironmentVariable("Auth0__Domain", "trip-planner-verification.invalid");
        Environment.SetEnvironmentVariable("Auth0__Audience", Audience);

        await using var database = new KpzDbContext(new DbContextOptionsBuilder<KpzDbContext>()
            .UseSqlServer(connection.ConnectionString).Options);

        try
        {
            await PrepareLegacyDataAsync(database);
            return await RunAsync(args[0], database);
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    private static async Task<int> RunAsync(string collection, KpzDbContext database)
    {
        var key = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
        using var factory = new VerificationHost(key);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();
        await CheckMigrationHistoryAsync(database);
        await VerifyLegacyDataAsync(database);
        var actors = new[] { "owner", "participant", "reader", "other" };
        foreach (var actor in actors)
            database.Users.Add(new User
            {
                Auth0Subject = Subject(actor), Email = $"{actor}@example.test", FullName = actor,
                PasswordHash = "verification-jwt-only"
            });
        await database.SaveChangesAsync();

        await CheckOpenApiAsync(client, collection);
        var ownerToken = Mint(key, "owner", [.. ReaderPermissions, "create:routes", "create:trips"]);
        var participantToken = Mint(key, "participant", ReaderPermissions);
        var readerToken = Mint(key, "reader", ReaderPermissions);
        await CheckPermissionsAsync(client, key, ownerToken, readerToken);

        var variables = new Dictionary<string, string>
        {
            ["baseUrl"] = client.BaseAddress!.ToString().TrimEnd('/'),
            ["ownerToken"] = ownerToken,
            ["participantToken"] = participantToken,
            ["readerToken"] = readerToken
        };
        await CheckTravelWorkspaceAsync(client, ownerToken, readerToken);
        await CheckRouteCopyAsync(client, database, ownerToken, readerToken,
            Mint(key, "reader", [.. ReaderPermissions, "create:routes"]));
        return await RunNewmanAsync(Path.GetFullPath(collection), variables);
    }

    private static async Task CheckTravelWorkspaceAsync(HttpClient client, string owner, string reader)
    {
        var import = await Task.WhenAll(Enumerable.Range(0, 2)
            .Select(_ => Read(HttpMethod.Post, "/api/trips/demo", owner, new { })));
        if (import.Sum(x => x.GetProperty("imported").GetInt32()) != 10)
            throw new InvalidOperationException("Demo trips were missing or duplicated.");

        var result = await Read(HttpMethod.Get, "/api/trips?search=Рим&status=planned&travelType=group", owner);
        var rome = result.GetProperty("items").EnumerateArray().Single();
        if (rome.GetProperty("tripName").GetString() != "Античний Рим" ||
            rome.GetProperty("memberNames").GetArrayLength() != 1 ||
            rome.GetProperty("coverUrl").GetString() != "/images/rome-panorama.jpg")
            throw new InvalidOperationException("Trip search or card metadata is incomplete.");

        var tripId = rome.GetProperty("tripId").GetInt32();
        var path = $"/api/trips/{tripId}";
        var itinerary = await Read(HttpMethod.Get, path + "/itinerary?pageSize=100", owner);
        var stops = itinerary.GetProperty("items").EnumerateArray().ToArray();
        if (stops.Length < 10 || !stops.Any(x => x.GetProperty("latitude").GetDecimal() == 41.8902m) ||
            !stops.Any(x => x.GetProperty("bookings").GetArrayLength() != 0))
            throw new InvalidOperationException("Demo points and bookings were not imported.");

        var readerProfile = await Read(HttpMethod.Get, "/api/test/protected", reader);
        var userId = readerProfile.GetProperty("plannerUserId").GetInt32();
        using var invited = await ExpectAsync(client, HttpMethod.Post, path + "/members", owner,
            new { userId, role = "Observer" }, HttpStatusCode.Created);
        var observerTrip = await Read(HttpMethod.Get, path, reader);
        if (observerTrip.GetProperty("canCollaborate").GetBoolean())
            throw new InvalidOperationException("A read-only member was granted editing permissions.");
        using var denied = await ExpectAsync(client, HttpMethod.Get, path + "/documents", reader, null, HttpStatusCode.Forbidden);
        using var promoted = await ExpectAsync(client, HttpMethod.Put, path + $"/members/{userId}", owner,
            new { role = "Participant" }, HttpStatusCode.NoContent);

        var document = await Read(HttpMethod.Post, path + "/documents", reader,
            new { name = "Sample checklist", category = "Tickets", ready = true, required = true,
                fileName = "sample.txt", fileContent = Convert.ToBase64String("demo test"u8) });
        var docId = document.GetProperty("id").GetInt32();
        var docPath = path + $"/documents/{docId}";
        using var download = await ExpectAsync(client, HttpMethod.Get, docPath + "/file", owner, null, HttpStatusCode.OK);
        if (await download.Content.ReadAsStringAsync() != "demo test")
            throw new InvalidOperationException("The attachment did not round-trip.");
        using var removed = await ExpectAsync(client, HttpMethod.Delete, docPath, owner, null, HttpStatusCode.NoContent);

        var added = await PostAsync(client, path + "/itinerary", reader, new {
            itineraryItemTypeId = 1, title = "Metro", startDateTime = "2027-08-04T12:00:00",
            endDateTime = "2027-08-04T12:20:00", latitude = 41.89, longitude = 12.49, transportMode = "metro",
            booking = new { bookingNumber = "DEMO-TEST", provider = "Metro", price = 15, currency = "EUR", status = "confirmed" }
        });
        var bookingId = added.GetProperty("bookings")[0].GetProperty("bookingId").GetInt32();
        var itemId = added.GetProperty("itemId").GetInt32();
        using var bookingRemoved = await ExpectAsync(client, HttpMethod.Delete, path + $"/bookings/{bookingId}", reader, null, HttpStatusCode.NoContent);
        using var eventRemoved = await ExpectAsync(client, HttpMethod.Delete, path + $"/itinerary/{itemId}", reader, null, HttpStatusCode.NoContent);

        var empty = await PostAsync(client, "/api/trips", owner, new {
            tripName = "Empty workspace", destination = "Lviv", startDate = "2027-09-10", endDate = "2027-09-11",
            startEmpty = true, tripCategoryId = 1, travelType = "solo", status = "draft"
        });
        using var emptyDeleted = await ExpectAsync(client, HttpMethod.Delete, $"/api/trips/{empty.GetProperty("tripId").GetInt32()}", owner, null, HttpStatusCode.NoContent);
        using var deleted = await ExpectAsync(client, HttpMethod.Delete, path, owner, null, HttpStatusCode.NoContent);
        Console.WriteLine("Demo import, search, read-only membership, documents, attachments and bookings verified.");

        async Task<JsonElement> Read(HttpMethod method, string url, string token, object? payload = null)
        {
            using var response = await ExpectAsync(client, method, url, token, payload, HttpStatusCode.OK);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.Clone();
        }
    }

    private static async Task CheckRouteCopyAsync(HttpClient client, KpzDbContext database,
        string owner, string reader, string copyOwner)
    {
        var first = new
        {
            sequence = 0, itineraryItemTypeId = 4, title = "Original point",
            startDateTime = "2027-08-01T10:00:00", endDateTime = "2027-08-01T11:00:00",
            latitude = 41.89, longitude = 12.49
        };
        var source = await PostAsync(client, "/api/routes", owner, new { name = "Copy source", points = new[] { first } });
        var sourceId = source.GetProperty("routeId").GetInt32();
        var sourcePath = $"/api/routes/{sourceId}";
        using var privateRoute = await ExpectAsync(client, HttpMethod.Post, sourcePath + "/copy",
            copyOwner, new { }, HttpStatusCode.NotFound);
        await PostAsync(client, sourcePath + "/comments", owner, new { content = "Stored source comment" });
        if (!await database.RouteComments.AsNoTracking().AnyAsync(x => x.RouteId == sourceId && x.Content == "Stored source comment"))
            throw new InvalidOperationException("The API accepted a comment without persisting it.");

        using var published = await ExpectAsync(client, HttpMethod.Post, sourcePath + "/share", owner,
            new { isShared = true }, HttpStatusCode.OK);
        using var denied = await ExpectAsync(client, HttpMethod.Post, sourcePath + "/copy",
            reader, new { }, HttpStatusCode.Forbidden);
        var copy = await PostAsync(client, sourcePath + "/copy", copyOwner, new { });
        var copyId = copy.GetProperty("routeId").GetInt32();
        var copiedPath = $"/api/routes/{copyId}";
        var points = copy.GetProperty("points");
        if (copy.GetProperty("ownerId").GetInt32() == source.GetProperty("ownerId").GetInt32() ||
            copy.GetProperty("isShared").GetBoolean() || copy.GetProperty("tripId").ValueKind != JsonValueKind.Null ||
            points.GetArrayLength() != 1 || points[0].GetProperty("latitude").GetDecimal() != 41.89m)
            throw new InvalidOperationException("The route was not copied as an independent, private template.");

        var edited = first with { title = "Edited point" };
        var added = first with { sequence = 1, title = "New point" };
        using var save = await ExpectAsync(client, HttpMethod.Put, copiedPath, copyOwner,
            new { name = "My copy", points = new[] { edited, added } }, HttpStatusCode.OK);
        using var remove = await ExpectAsync(client, HttpMethod.Put, copiedPath, copyOwner,
            new { name = "My copy", points = new[] { added } }, HttpStatusCode.OK);
        var copiedTitles = await database.RoutePoints.AsNoTracking().Where(x => x.RouteId == copyId)
            .Select(x => x.Title).ToArrayAsync();
        var originalTitle = await database.RoutePoints.AsNoTracking().Where(x => x.RouteId == sourceId)
            .Select(x => x.Title).SingleAsync();
        if (!copiedTitles.SequenceEqual(new[] { "New point" }) || originalTitle != first.title ||
            !await database.RouteComments.AsNoTracking().AnyAsync(x => x.RouteId == sourceId) ||
            await database.RouteComments.AsNoTracking().AnyAsync(x => x.RouteId == copyId))
            throw new InvalidOperationException("Editing the new template affected the original route or its comments.");

        using var removedCopy = await ExpectAsync(client, HttpMethod.Delete, copiedPath, copyOwner, null, HttpStatusCode.NoContent);
        using var removedSource = await ExpectAsync(client, HttpMethod.Delete, sourcePath, owner, null, HttpStatusCode.NoContent);
        Console.WriteLine("Private route copying, point CRUD and SQL comment persistence verified.");
    }

    private static async Task CheckMigrationHistoryAsync(KpzDbContext database)
    {
        var expected = database.Database.GetMigrations().ToArray();
        var applied = await database.Database.GetAppliedMigrationsAsync();
        if (!expected.SequenceEqual(applied))
            throw new InvalidOperationException("The API did not record all migrations in dbo.__EFMigrationsHistory.");

        Console.WriteLine($"All {expected.Length} migrations are recorded in dbo.__EFMigrationsHistory.");
    }

    private static async Task PrepareLegacyDataAsync(KpzDbContext db)
    {
        await db.Database.MigrateAsync("20261118180000_AddCommentsAndRouteCopies");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT dbo.Users (FullName, Email, PasswordHash, Auth0Subject)
            VALUES ('Legacy owner', 'legacy-owner@example.test', 'verification', 'verification|legacy-owner');
            DECLARE @owner int = SCOPE_IDENTITY();
            INSERT dbo.Users (FullName, Email, PasswordHash)
            VALUES ('Legacy editor', 'legacy-editor@example.test', 'verification');
            DECLARE @editor int = SCOPE_IDENTITY();

            INSERT dbo.Trips (TripName, Destination, StartDate, EndDate, OwnerId, TripCategoryId)
            VALUES ('Legacy copied trip', 'Kyiv', '2027-01-01', '2027-01-02', @owner, 1);
            DECLARE @trip int = SCOPE_IDENTITY();
            INSERT dbo.Trips (TripName, Destination, StartDate, EndDate, OwnerId, TripCategoryId)
            VALUES ('Legacy trip without route', 'Kyiv', '2027-01-01', '2027-01-02', @owner, 1);
            INSERT dbo.TripMembers (TripId, UserId, Role) VALUES (@trip, @editor, 'Editor');

            INSERT dbo.Routes (OwnerId, Name, IsShared) VALUES (@owner, 'Legacy template', 1);
            DECLARE @source int = SCOPE_IDENTITY();
            INSERT dbo.Routes (OwnerId, TripId, SourceRouteId, Name, IsShared)
            VALUES (@owner, @trip, @source, 'Legacy copy', 0);
            DECLARE @copy int = SCOPE_IDENTITY();
            UPDATE dbo.Trips SET RouteId = @copy WHERE TripId = @trip;

            INSERT dbo.ItineraryItems (TripId, ItineraryItemTypeId, Title, StartDateTime, EndDateTime)
            VALUES (@trip, 4, 'Legacy stop', '2027-01-01T10:00:00', '2027-01-01T11:00:00');
            DECLARE @stop int = SCOPE_IDENTITY();
            INSERT dbo.Bookings (ItemId, BookingNumber, Provider, BookingDate, Price, Status)
            VALUES (@stop, 'LEGACY-1', 'Verification', '2026-12-01', 5, 'Confirmed');

            INSERT dbo.TripComments (TripId, UserId, Content) VALUES (@trip, @editor, 'Legacy trip comment');
            INSERT dbo.RouteComments (TripId, RouteId, UserId, Content)
            VALUES (@trip, @copy, @editor, 'Legacy route comment');
            INSERT dbo.ItineraryItemComments (TripId, RouteId, ItineraryItemId, UserId, Content)
            VALUES (@trip, @copy, @stop, @editor, 'Legacy point comment');
            """);
    }

    private static async Task VerifyLegacyDataAsync(KpzDbContext db)
    {
        var trip = await db.Trips.AsNoTracking()
            .Include(x => x.Route).Include(x => x.SourceRoute).Include(x => x.Members)
            .Include(x => x.ItineraryItems).ThenInclude(x => x.Bookings).AsSplitQuery()
            .SingleAsync(x => x.TripName == "Legacy copied trip");

        if (trip.IsPublic || trip.Route?.Name != "Legacy copy" || trip.SourceRoute?.Name != "Legacy template" ||
            !trip.Members.Any(x => x.UserId == trip.OwnerId && x.Role == "Owner") ||
            !trip.Members.Any(x => x.UserId != trip.OwnerId && x.Role == "Participant") ||
            trip.ItineraryItems.Single().Bookings.Single().BookingNumber != "LEGACY-1" ||
            await db.TripComments.CountAsync(x => x.TripId == trip.TripId && x.Content == "Legacy trip comment") != 1 ||
            await db.RouteComments.CountAsync(x => x.Route.TripId == trip.TripId && x.Content == "Legacy route comment") != 1 ||
            await db.ItineraryItemComments.CountAsync(x => x.ItineraryItem!.TripId == trip.TripId && x.Content == "Legacy point comment") != 1 ||
            !await db.Routes.AnyAsync(x => x.Trip != null && x.Trip.TripName == "Legacy trip without route"))
            throw new InvalidOperationException("Legacy data was not carried forward correctly.");

        Console.WriteLine("Legacy migration preserved routes, trip membership, bookings and all three comment types.");
    }

    private static async Task CheckOpenApiAsync(HttpClient client, string collectionPath)
    {
        using var openApi = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var root = openApi.RootElement;
        if (root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer")
                .GetProperty("scheme").GetString() != "bearer")
            throw new InvalidOperationException("Missing Bearer authentication in OpenAPI.");

        var operation = root.GetProperty("paths").GetProperty("/api/trips/{tripId}/itinerary").GetProperty("get");
        if (operation.GetProperty("security").GetArrayLength() == 0 ||
            !operation.GetProperty("responses").GetProperty("200").GetProperty("content")
                .GetProperty("application/json").TryGetProperty("example", out _))
            throw new InvalidOperationException("Missing operation security or response example.");

        using var collection = JsonDocument.Parse(await File.ReadAllTextAsync(collectionPath));
        var collectionItems = collection.RootElement.GetProperty("item").EnumerateArray()
            .SelectMany(group => group.GetProperty("item").EnumerateArray()).ToArray();
        var paths = root.GetProperty("paths");
        var descriptions = paths.EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject())
            .Where(method => method.Value.ValueKind == JsonValueKind.Object && method.Value.TryGetProperty("description", out _))
            .Select(method => method.Value.GetProperty("description").GetString() ?? "").ToArray();
        var documented = descriptions.SelectMany(description => description.Split('\n'))
            .Count(line => line.StartsWith("- **", StringComparison.Ordinal) &&
                line.Contains(", HTTP ", StringComparison.Ordinal));
        if (documented != collectionItems.Length)
            throw new InvalidOperationException($"Scalar shows {documented} of {collectionItems.Length} collection scenarios.");

        var download = paths.GetProperty("/api/trips/{tripId}/documents/{id}/file").GetProperty("get")
            .GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("application/octet-stream");
        if (download.GetProperty("schema").GetProperty("format").GetString() != "binary" ||
            !paths.GetProperty("/api/routes/{id}/copy").GetProperty("post").GetProperty("responses")
                .GetProperty("201").GetProperty("content").GetProperty("application/json").TryGetProperty("example", out _) ||
            !paths.GetProperty("/api/trips/demo").GetProperty("post").GetProperty("responses")
                .GetProperty("200").GetProperty("content").GetProperty("application/json").TryGetProperty("example", out _))
            throw new InvalidOperationException("Missing Scalar metadata for an added operation.");

        var scalar = await client.GetStringAsync("/scalar/v1");
        if (!scalar.Contains("scalar", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Scalar did not serve its reference page.");
        Console.WriteLine("Scalar, OpenAPI, Postman scenario coverage and examples verified.");
    }

    private static async Task CheckPermissionsAsync(HttpClient client, SymmetricSecurityKey key, string owner, string reader)
    {
        using var candidate = new HttpRequestMessage(HttpMethod.Get, "/api/trips");
        candidate.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Mint(key, "reader", []));
        using var denied = await client.SendAsync(candidate);
        if (denied.StatusCode != HttpStatusCode.Forbidden)
            throw new InvalidOperationException("A token without read:trips did not receive 403.");

        var other = Mint(key, "other", [.. ReaderPermissions, "create:routes", "create:trips", "update:trips", "update:routes"]);
        var template = await PostAsync(client, "/api/routes", owner, new { name = "Permission check template" });
        var templateId = template.GetProperty("routeId").GetInt32();
        var body = new { routeId = templateId, tripName = "Permission check trip", destination = "Kyiv",
            tripCategoryId = 1, startDate = "2027-01-01", endDate = "2027-01-02", isPublic = true };
        var trip = await PostAsync(client, "/api/trips", owner, body);
        var tripId = trip.GetProperty("tripId").GetInt32();
        var routeId = trip.GetProperty("routeId").GetInt32();
        var otherTemplate = await PostAsync(client, "/api/routes", other, new { name = "Other owner's template" });
        var otherTemplateId = otherTemplate.GetProperty("routeId").GetInt32();
        var otherTrip = await PostAsync(client, "/api/trips", other, body with { routeId = otherTemplateId });
        var otherTripId = otherTrip.GetProperty("tripId").GetInt32();
        using var otherMembership = await ExpectAsync(client, HttpMethod.Get, $"/api/trips/{otherTripId}/members",
            other, null, HttpStatusCode.OK);
        await ExpectAsync(client, HttpMethod.Put, $"/api/trips/{tripId}", other, body, HttpStatusCode.Forbidden);
        await ExpectAsync(client, HttpMethod.Put, $"/api/routes/{routeId}", other, new { name = "Other owner" }, HttpStatusCode.Forbidden);
        await ExpectAsync(client, HttpMethod.Post, "/api/trips", reader, body, HttpStatusCode.Forbidden);
        using var caseMismatch = await ExpectAsync(client, HttpMethod.Get, "/api/test/protected",
            Mint(key, "OWNER", ReaderPermissions), null, HttpStatusCode.OK);
        using var account = JsonDocument.Parse(await caseMismatch.Content.ReadAsStringAsync());
        if (account.RootElement.GetProperty("plannerUserId").ValueKind != JsonValueKind.Null)
            throw new InvalidOperationException("A case-mismatched subject resolved to the owner.");

        await ExpectAsync(client, HttpMethod.Delete, $"/api/trips/{otherTripId}", other, null, HttpStatusCode.NoContent);
        await ExpectAsync(client, HttpMethod.Delete, $"/api/routes/{otherTemplateId}", other, null, HttpStatusCode.NoContent);
        await ExpectAsync(client, HttpMethod.Delete, $"/api/trips/{tripId}", owner, null, HttpStatusCode.NoContent);
        await ExpectAsync(client, HttpMethod.Delete, $"/api/routes/{templateId}", owner, null, HttpStatusCode.NoContent);
        Console.WriteLine("Missing base permission, creator permission, and cross-owner checks verified.");
    }

    private static async Task<JsonElement> PostAsync(HttpClient client, string path, string token, object data)
    {
        using var response = await ExpectAsync(client, HttpMethod.Post, path, token, data, HttpStatusCode.Created);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    private static async Task<HttpResponseMessage> ExpectAsync(
        HttpClient client, HttpMethod method, string path, string token, object? data, HttpStatusCode status)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (data is not null)
            request.Content = new StringContent(JsonSerializer.Serialize(data), System.Text.Encoding.UTF8, "application/json");
        var response = await client.SendAsync(request);
        if (response.StatusCode == status)
            return response;
        using (response)
            throw new InvalidOperationException($"{method} {path}: expected {(int)status}, got {(int)response.StatusCode}. " +
                await response.Content.ReadAsStringAsync());
    }

    private static string Mint(SymmetricSecurityKey key, string actor, IEnumerable<string> permissions)
    {
        var claims = new[] { new Claim("sub", Subject(actor)) }
            .Concat(permissions.Select(permission => new Claim("permissions", permission)));
        var token = new JwtSecurityToken(Issuer, Audience, claims, expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string Subject(string actor) => $"verification|{actor}";

    private static async Task<int> RunNewmanAsync(string collection, Dictionary<string, string> variables)
    {
        var env = Path.Combine(Path.GetTempPath(), $"trip-planner-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(env, JsonSerializer.Serialize(new
            {
                name = "Disposable local verification",
                values = variables.Select(pair => new { key = pair.Key, value = pair.Value, enabled = true })
            }));
            var start = new ProcessStartInfo
            {
                FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "npm",
                UseShellExecute = false
            };
            if (OperatingSystem.IsWindows())
            {
                start.ArgumentList.Add("/d");
                start.ArgumentList.Add("/c");
                start.ArgumentList.Add("npm.cmd");
            }
            foreach (var arg in new[] { "exec", "--yes", "--package=newman@6.2.3", "--", "newman", "run", collection, "-e", env })
                start.ArgumentList.Add(arg);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Newman.");
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        finally
        {
            File.Delete(env);
        }
    }

    private sealed class VerificationHost(SymmetricSecurityKey key) : WebApplicationFactory<Web_API.Controllers.TripsController>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    var config = new OpenIdConnectConfiguration { Issuer = Issuer };
                    config.SigningKeys.Add(key);
                    options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(config);
                    options.TokenValidationParameters.ValidIssuer = Issuer;
                    options.TokenValidationParameters.ValidAudience = Audience;
                    options.TokenValidationParameters.IssuerSigningKey = key;
                    options.TokenValidationParameters.ValidateIssuerSigningKey = true;
                });
            });
        }
    }
}

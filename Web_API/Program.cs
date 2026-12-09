using System.IO.Compression;
using Kpz.Lab2.Data;
using Web_API.Authorization;
using Web_API.Services;
using Web_API.ErrorHandling;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.ResponseCompression;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddDocumentTransformer<PostmanOpenApiScenarios>();
    options.AddOperationTransformer<BearerOperationSecurityTransformer>();
    options.AddOperationTransformer<PlannerOpenApiExamples>();
    options.AddOperationTransformer<PostmanOpenApiScenarios>();
});

var auth0Domain = builder.Configuration["Auth0:Domain"]
    ?? throw new InvalidOperationException("Auth0:Domain must be configured.");
var audience = builder.Configuration["Auth0:Audience"]
    ?? throw new InvalidOperationException("Auth0:Audience must be configured.");
var connectionString = builder.Configuration.GetConnectionString("KpzDb")
    ?? throw new InvalidOperationException("Connection string KpzDb must be configured.");

// Сервіси та DbContext використовують одну область дії на HTTP-запит.
builder.Services.AddDbContext<KpzDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<ITripService, TripService>();
builder.Services.AddScoped<IItineraryItemService, ItineraryItemService>();
builder.Services.AddScoped<ITripMemberService, TripMemberService>();
builder.Services.AddScoped<ITripCommentService, TripCommentService>();
builder.Services.AddScoped<CommentService>();
builder.Services.AddScoped<RouteService>();
builder.Services.AddScoped<PlannerAccess>();
builder.Services.AddScoped<DemoTripImporter>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = $"https://{auth0Domain.Trim().TrimEnd('/')}/";
        options.Audience = audience;
        options.RequireHttpsMetadata = true;
        options.MapInboundClaims = false;
    });

builder.Services.AddAuthorization(options =>
{
    AddPermissionPolicy(options, AuthorizationPolicies.ReadRoutes, AuthorizationPolicies.ReadRoutesPermission);
    AddPermissionPolicy(options, AuthorizationPolicies.CreateRoutes, AuthorizationPolicies.CreateRoutesPermission);
    AddPermissionPolicy(options, AuthorizationPolicies.ShareRoutes, AuthorizationPolicies.ShareRoutesPermission);
    AddPermissionPolicy(options, AuthorizationPolicies.ReadTrips, AuthorizationPolicies.ReadTripsPermission);
    AddPermissionPolicy(options, AuthorizationPolicies.CreateTrips, AuthorizationPolicies.CreateTripsPermission);
    AddPermissionPolicy(options, AuthorizationPolicies.ReadItinerary, AuthorizationPolicies.ReadItineraryPermission);
    AddPermissionPolicy(options, AuthorizationPolicies.ReadComments, AuthorizationPolicies.ReadCommentsPermission);
    AddPermissionPolicy(options, AuthorizationPolicies.CreateComments, AuthorizationPolicies.CreateCommentsPermission);
    AddPermissionPolicy(options, AuthorizationPolicies.UpdateComments, AuthorizationPolicies.UpdateCommentsPermission);
    AddPermissionPolicy(options, AuthorizationPolicies.DeleteComments, AuthorizationPolicies.DeleteCommentsPermission);

    // Анонімний доступ дозволяється явно через AllowAnonymous.
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

static void AddPermissionPolicy(AuthorizationOptions options, string policyName, string permission) =>
    options.AddPolicy(policyName, policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.AddRequirements(new PermissionRequirement(permission));
    });
// Обробник дозволів перевіряє лише твердження токена, тому достатньо одного екземпляра.
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
// Обробник членства використовує DbContext поточного запиту.
builder.Services.AddScoped<IAuthorizationHandler, TripAccessHandler>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<KpzDbContext>();
    // EF Core застосовує нові міграції та записує їх у dbo.__EFMigrationsHistory.
    await db.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapGet("/", () => Results.Redirect("/scalar/v1")).AllowAnonymous();
    app.MapScalarApiReference(options => options
        .WithTitle("Trip Planner API")
        .AddPreferredSecuritySchemes("Bearer"))
        .AllowAnonymous();
}
// Перехоплюємо необроблені винятки та повертаємо клієнту безпечну відповідь.
app.UseExceptionHandler();
app.UseResponseCompression();
app.UseHttpsRedirection();
app.UseStatusCodePages(async statusCodeContext =>
{
    var response = statusCodeContext.HttpContext.Response;
    var (error, message) = response.StatusCode switch
    {
        StatusCodes.Status401Unauthorized => ("Unauthorized", "Потрібна автентифікація. Передайте дійсний access token."),
        StatusCodes.Status403Forbidden => ("Forbidden", "Недостатньо дозволів для виконання цього запиту."),
        StatusCodes.Status404NotFound => ("Not Found", "Ресурс не знайдено або у вас немає до нього доступу."),
        _ => ("Error", "Запит не вдалося виконати.")
    };

    response.ContentType = "application/json; charset=utf-8";
    await response.WriteAsJsonAsync(new
    {
        Status = response.StatusCode,
        Error = error,
        Message = message,
        Path = statusCodeContext.HttpContext.Request.Path.Value
    });
});
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;



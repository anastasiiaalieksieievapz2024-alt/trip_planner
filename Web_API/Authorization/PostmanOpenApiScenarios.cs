using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Web_API.Authorization;

internal sealed partial class PostmanOpenApiScenarios : IOpenApiDocumentTransformer, IOpenApiOperationTransformer
{
    private static readonly Lazy<Scenario[]> Scenarios = new(LoadScenarios);

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        var scenarios = Scenarios.Value;
        document.Info.Description = $"""
            ## Перевірка Trip Planner

            У розділах операцій наведено **{scenarios.Length} запитів і {scenarios.Sum(scenario => scenario.Tests.Length)} перевірок Postman**. Для кожного сценарію вказано роль, очікуваний HTTP-статус і назви перевірок.

            У Scalar виберіть **Test Request**, вставте access token відповідної ролі в **Bearer** і підставте ідентифікатори з попередніх відповідей. Для негативного сценарію без входу виконайте запит без токена. Для ручних дій створення й видалення використовуйте тестові поїздки.

            Для автоматичного прогону відкрийте колекцію **Trip Planner – Owner, Participant and Reader** у Postman і запустіть папки 01–04. Postman виконує перевірки та переносить ідентифікатори між запитами. Поточна колекція містить усі ці перевірки.

            Папки 01–04 охоплюють створення подорожі з власним маршрутом, зміну ролей, документи, бронювання й вкладення. Додаткова папка 05 перевіряє імпорт демо-подорожей і залишає їх у тестовому акаунті власника.
            """;
        return Task.CompletedTask;
    }

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var path = Normalize(context.Description.RelativePath ?? "");
        var matches = Scenarios.Value.Where(scenario =>
            scenario.Method == context.Description.HttpMethod && scenario.Path == path).ToArray();
        if (matches.Length == 0)
            return Task.CompletedTask;

        var lines = matches.Select(scenario =>
        {
            var checks = string.Join("; ", scenario.Tests);
            var details = $"\n  `{scenario.Method} {scenario.Target}`";
            if (scenario.Body is not null)
                details += $"\n  Тіло запиту `{scenario.Body}`.";
            return $"- **{scenario.Name}** ({scenario.Group}, {scenario.Role}, HTTP {scenario.Status}) — {checks}{details}";
        });
        var section = "### Сценарії Postman\n\n" + string.Join("\n", lines);
        operation.Description = string.IsNullOrWhiteSpace(operation.Description)
            ? section : operation.Description + "\n\n" + section;

        operation.Responses ??= new OpenApiResponses();
        foreach (var status in matches.Select(scenario => scenario.Status).Distinct())
        {
            var key = status.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!operation.Responses.ContainsKey(key))
                operation.Responses.Add(key, new OpenApiResponse { Description = "Очікуваний статус у сценарії Postman." });
        }

        return Task.CompletedTask;
    }

    private static Scenario[] LoadScenarios()
    {
        using var stream = typeof(PostmanOpenApiScenarios).Assembly.GetManifestResourceStream("TripPlanner.PostmanCollection")
            ?? throw new InvalidOperationException("The Postman collection is missing from the API assembly.");
        using var collection = JsonDocument.Parse(stream);
        return collection.RootElement.GetProperty("item").EnumerateArray()
            .SelectMany(folder => folder.GetProperty("item").EnumerateArray()
                .Select(item => ParseScenario(folder.GetProperty("name").GetString()!, item)))
            .ToArray();
    }

    private static Scenario ParseScenario(string group, JsonElement item)
    {
        var request = item.GetProperty("request");
        var path = string.Join("/", request.GetProperty("url").GetProperty("path")
            .EnumerateArray().Select(part => part.GetString()));
        var auth = request.GetProperty("auth");
        var role = auth.GetProperty("type").GetString() == "noauth" ? "без токена" :
            auth.GetProperty("bearer")[0].GetProperty("value").GetString() switch
            {
                "{{ownerToken}}" => "власник",
                "{{participantToken}}" => "учасник",
                "{{readerToken}}" => "читач",
                var token => token ?? "Bearer"
            };
        var scripts = item.GetProperty("event").EnumerateArray()
            .Where(entry => entry.GetProperty("listen").GetString() == "test")
            .SelectMany(entry => entry.GetProperty("script").GetProperty("exec").EnumerateArray())
            .Select(line => line.GetString());
        var script = string.Join("\n", scripts);
        var tests = TestName().Matches(script).Select(match => match.Groups[1].Value).ToArray();
        var status = int.Parse(ExpectedStatus().Match(script).Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var target = request.GetProperty("url").GetProperty("raw").GetString()!;
        const string baseVariable = "{{baseUrl}}";
        if (target.StartsWith(baseVariable, StringComparison.Ordinal))
            target = target[baseVariable.Length..];
        var rawBody = request.TryGetProperty("body", out var body) && body.TryGetProperty("raw", out var raw)
            ? string.Join(" ", raw.GetString()!.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            : null;
        return new Scenario(group, item.GetProperty("name").GetString()!, request.GetProperty("method").GetString()!,
            Normalize(path), role, status, tests, target, rawBody);
    }

    private static string Normalize(string path) =>
        RouteParameter().Replace(path.Trim('/'), "{}").ToLowerInvariant();

    [GeneratedRegex("""\{+[^{}]+\}+""")]
    private static partial Regex RouteParameter();

    [GeneratedRegex(@"pm\.test\(\s*""([^""]+)""")]
    private static partial Regex TestName();

    [GeneratedRegex("""pm\.response\.to\.have\.status\(\s*(\d{3})\s*\)""")]
    private static partial Regex ExpectedStatus();

    private sealed record Scenario(string Group, string Name, string Method, string Path, string Role, int Status, string[] Tests, string Target, string? Body);
}

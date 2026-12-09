using System;

namespace TripPlanner.Avalonia.Services;

internal sealed record TravelSettings(Uri Authority, string? ClientId, string Audience, Uri ApiBase)
{
    public static TravelSettings FromEnvironment()
    {
        var authority = Environment.GetEnvironmentVariable("TRIPPLANNER_AUTH0_DOMAIN")
            ?? "dev-p6goqvx1cam1gt2v.us.auth0.com";
        var api = Environment.GetEnvironmentVariable("TRIPPLANNER_API_URL") ?? "https://localhost:7198/api/";
        if (!Uri.TryCreate("https://" + authority, UriKind.Absolute, out var issuer)
            || issuer.UserInfo.Length > 0 || issuer.PathAndQuery != "/" || issuer.Fragment.Length > 0
            || !Uri.TryCreate(api.TrimEnd('/') + "/", UriKind.Absolute, out var address)
            || (address.Scheme != Uri.UriSchemeHttps && (address.Scheme != Uri.UriSchemeHttp || !address.IsLoopback))
            || address.UserInfo.Length > 0 || address.Query.Length > 0 || address.Fragment.Length > 0)
        {
            throw new InvalidOperationException("Перевірте домен Auth0 і базову адресу Web API.");
        }

        return new(issuer, Environment.GetEnvironmentVariable("TRIPPLANNER_AUTH0_CLIENT_ID")?.Trim(),
            Environment.GetEnvironmentVariable("TRIPPLANNER_AUTH0_AUDIENCE") ?? "https://trip-planner-api", address);
    }
}

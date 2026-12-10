using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace TripPlanner.Avalonia.Services;

internal sealed record AccountProfile(
    [property: JsonPropertyName("sub")] string? Subject,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("nickname")] string? Nickname,
    [property: JsonPropertyName("email")] string? Email);

internal sealed class Auth0SignIn(HttpClient http, TravelSettings settings)
{
    public sealed record Activation(
        [property: JsonPropertyName("device_code")] string DeviceCode,
        [property: JsonPropertyName("user_code")] string UserCode,
        [property: JsonPropertyName("verification_uri_complete")] Uri VerificationUrl,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("interval")] int Interval);

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("error")] string? Error);

    public async Task<Activation> StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(settings.ClientId))
        {
            throw new InvalidOperationException("Задайте TRIPPLANNER_AUTH0_CLIENT_ID для Native-застосунку Auth0.");
        }

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = settings.ClientId,
            ["audience"] = settings.Audience,
            ["scope"] = "openid profile email read:trips create:trips read:routes create:routes share:routes read:itinerary " +
                "read:comments create:comments update:comments delete:comments",
        });
        using var response = await http.PostAsync(new Uri(settings.Authority, "oauth/device/code"), form, cancellationToken);
        response.EnsureSuccessStatusCode();
        var activation = await response.Content.ReadFromJsonAsync<Activation>(cancellationToken);
        if (activation is null || string.IsNullOrWhiteSpace(activation.DeviceCode)
            || string.IsNullOrWhiteSpace(activation.UserCode) || activation.ExpiresIn <= 0
            || activation.VerificationUrl is not { IsAbsoluteUri: true, Scheme: "https" } verification
            || verification.Authority != settings.Authority.Authority || verification.UserInfo.Length > 0)
        {
            throw new InvalidOperationException("Auth0 повернув некоректні дані для входу.");
        }
        return activation;
    }

    public async Task<AccountProfile?> GetProfileAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(settings.Authority, "userinfo"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        try
        {
            using var response = await http.SendAsync(request, timeout.Token);
            return response.IsSuccessStatusCode
                ? await response.Content.ReadFromJsonAsync<AccountProfile>(timeout.Token) : null;
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested
            && error is HttpRequestException or JsonException or OperationCanceledException)
        {
            return null;
        }
    }

    public async Task<string> FinishAsync(Activation activation, CancellationToken cancellationToken)
    {
        using var expires = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        expires.CancelAfter(TimeSpan.FromSeconds(activation.ExpiresIn));
        var interval = TimeSpan.FromSeconds(activation.Interval > 0 ? activation.Interval : 5);

        try
        {
            while (true)
            {
                await Task.Delay(interval, expires.Token);
                using var form = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code",
                    ["client_id"] = settings.ClientId!,
                    ["device_code"] = activation.DeviceCode,
                });
                using var response = await http.PostAsync(new Uri(settings.Authority, "oauth/token"), form, expires.Token);
                if ((int)response.StatusCode == 429)
                {
                    var retryAfter = response.Headers.RetryAfter;
                    var delay = retryAfter?.Delta ?? retryAfter?.Date - DateTimeOffset.UtcNow;
                    interval += TimeSpan.FromSeconds(5);
                    if (delay > interval)
                    {
                        interval = delay.Value;
                    }
                    continue;
                }

                var token = await response.Content.ReadFromJsonAsync<TokenResponse>(expires.Token);
                if (response.IsSuccessStatusCode && !string.IsNullOrWhiteSpace(token?.AccessToken))
                {
                    return token.AccessToken;
                }

                switch (token?.Error)
                {
                    case "authorization_pending":
                        break;
                    case "slow_down":
                        interval += TimeSpan.FromSeconds(5);
                        break;
                    case "access_denied":
                        throw new InvalidOperationException("Вхід відхилено в браузері.");
                    case "expired_token":
                        throw new InvalidOperationException("Код входу сплив. Почніть вхід знову.");
                    default:
                        throw new InvalidOperationException("Auth0 не зміг завершити вхід.");
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && expires.IsCancellationRequested)
        {
            throw new InvalidOperationException("Код входу сплив. Почніть вхід знову.");
        }
    }
}

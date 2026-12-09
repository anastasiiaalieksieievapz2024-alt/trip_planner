using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TripPlanner.Avalonia.Services;
using Xunit;

namespace TripPlanner.Avalonia.Tests;

public sealed class Auth0ProfileTests
{
    [Fact]
    public async Task ReadsTheNameAndEmailFromAuth0UserInfoUsingTheSessionToken()
    {
        using var handler = new Auth0Stub();
        using var http = new HttpClient(handler);
        var settings = new TravelSettings(new Uri("https://auth.example/"), "test", "test", new Uri("https://api.example/api/"));
        var profile = await new Auth0SignIn(http, settings).GetProfileAsync("test-token", CancellationToken.None);

        Assert.NotNull(profile);
        Assert.Equal("auth0|test", profile.Subject);
        Assert.Equal("Олена Коваль", profile.Name);
        Assert.Equal("user@example.test", profile.Email);
    }

    private sealed class Auth0Stub : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("https://auth.example/userinfo", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("test-token", request.Headers.Authorization?.Parameter);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"sub":"auth0|test","name":"Олена Коваль","email":"user@example.test"}
                    """, Encoding.UTF8, "application/json"),
            });
        }
    }
}

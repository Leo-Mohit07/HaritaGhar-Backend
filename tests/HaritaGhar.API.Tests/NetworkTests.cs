using System.Net;

namespace HaritaGhar.API.Tests;

public sealed class NetworkTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private const string PublicPath = "/api/v1/master-data/units";

    private void RequireDocker() => Assert.SkipWhen(fixture.SkipReason is not null, fixture.SkipReason ?? string.Empty);

    [Theory]
    [InlineData(ApiFixture.AdminSite, true)]
    [InlineData("https://evil.example.com", false)]
    public async Task Only_our_own_websites_may_call_the_api(string origin, bool isAllowed)
    {
        RequireDocker();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/v1/admin/users");
        preflight.Headers.Add("Origin", origin);
        preflight.Headers.Add("Access-Control-Request-Method", "GET");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization");

        using var response = await fixture.NewSession().Client.SendAsync(preflight, TestContext.Current.CancellationToken);

        response.Headers.Contains("Access-Control-Allow-Origin").ShouldBe(isAllowed);
    }

    [Fact]
    public async Task Requests_are_limited_per_real_address()
    {
        RequireDocker();
        await using var factory = fixture.CreateFactory(requestsPerMinute: 20);

        async Task<HttpStatusCode> CallAsync(string address, string? forwardedFor = null, string path = PublicPath)
        {
            using var client = ApiFixture.CreateClient(factory, address);
            if (forwardedFor is not null)
            {
                client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);
            }

            using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
            return response.StatusCode;
        }

        // A stranger cannot escape the limit by inventing addresses. More than two windows' worth, so a new
        // minute starting halfway through cannot hide the refusals.
        var stranger = new List<HttpStatusCode>();
        for (var i = 0; i < 45; i++)
        {
            stranger.Add(await CallAsync("203.0.113.7", $"198.51.100.{i}"));
        }

        stranger.ShouldContain(HttpStatusCode.TooManyRequests);

        // Users behind our own proxy are told apart.
        for (var i = 0; i < 45; i++)
        {
            (await CallAsync(ApiFixture.TrustedProxy, $"198.51.100.{i}")).ShouldBe(HttpStatusCode.OK);
        }

        // Moving around inside one IPv6 network does not help either, and health checks are never refused.
        var sameNetwork = new List<HttpStatusCode>();
        for (var i = 0; i < 45; i++)
        {
            sameNetwork.Add(await CallAsync($"2001:db8:1:2::{i + 1:x}"));
            (await CallAsync("203.0.113.7", path: "/health")).ShouldBe(HttpStatusCode.OK);
        }

        sameNetwork.ShouldContain(HttpStatusCode.TooManyRequests);
    }
}

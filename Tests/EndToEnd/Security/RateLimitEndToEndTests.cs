using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Security;

[Collection("ContainerEnvSerial")]
public sealed class RateLimitEndToEndTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private MechanicWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _factory = new MechanicWebApplicationFactory(
            Fixture,
            new Dictionary<string, string?>
            {
                ["RateLimitMiddleware__AnonymousMaxAttempts"] = "3",
                ["RateLimitMiddleware__WindowMinutes"] = "1",
            });
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });
    }

    protected override Task OnDisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [SkippableFact]
    public async Task AnonymousRequests_ExceedingLimit_Return429AndForwardedForIsIgnored()
    {
        for (var i = 0; i < 3; i++)
        {
            var allowed = await _client.GetAsync("/api/v1/csrf/token");
            allowed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var limited = await _client.GetAsync("/api/v1/csrf/token");
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter.ShouldNotBeNull();

        using var spoofedRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/csrf/token");
        spoofedRequest.Headers.Add("X-Forwarded-For", "203.0.113.99");
        var spoofed = await _client.SendAsync(spoofedRequest);

        spoofed.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}

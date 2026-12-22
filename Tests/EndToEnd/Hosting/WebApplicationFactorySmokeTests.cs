using Application.Communication.Contracts;
using Domain.Security.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Hosting;

[Collection(nameof(DatabaseCollection))]
public sealed class WebApplicationFactorySmokeTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private MechanicWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _factory = new MechanicWebApplicationFactory(Fixture);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
        });
    }

    protected override Task OnDisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [SkippableFact]
    public async Task GetCsrfToken_Returns204AndSetsXsrfCookie()
    {
        var response = await _client.GetAsync("/api/v1/csrf/token");

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent);

        var cookies = response.Headers.GetValues("Set-Cookie").ToList();
        var xsrfCookie = cookies.FirstOrDefault(c => c.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal))
            .ShouldNotBeNull();
        xsrfCookie.ShouldContain("XSRF-TOKEN=");
        xsrfCookie.ToLowerInvariant().ShouldContain("samesite=strict");
        xsrfCookie.ToLowerInvariant().ShouldContain("secure");
        xsrfCookie.ToLowerInvariant().ShouldContain("path=/");
        xsrfCookie.ToLowerInvariant().ShouldNotContain("httponly");
    }

    [SkippableFact]
    public async Task GetMockGateway_InTesting_ReturnsHtmlPage()
    {
        var response = await _client.GetAsync("/api/v1/mock-gateway?orderId=order-123&amount=100");

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("Mock Payment Gateway");
        body.ShouldContain("order-123");
    }

    [SkippableFact]
    public async Task FakeSmsService_IsRegisteredAndRecordsLastCode()
    {
        var sms = _factory.Services.GetRequiredService<ISmsService>();
        sms.ShouldBeOfType<Tests.TestInfrastructure.Fakes.FakeSmsSender>();

        var sent = await sms.SendOtpSMSAsync(
            PhoneNumber.Create("09120000001"),
            OtpCode.Create("654321"));

        sent.ShouldBeTrue();
        _factory.FakeSms.GetLastCode("09120000001").ShouldBe("654321");
    }

    [SkippableFact]
    public async Task GetUnknownRoute_Returns404()
    {
        var response = await _client.GetAsync("/api/v1/this-route-does-not-exist");

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.NotFound);
    }
}

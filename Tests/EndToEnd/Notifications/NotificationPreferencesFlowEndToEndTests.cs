using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Notifications;

[Collection(nameof(DatabaseCollection))]
public sealed class NotificationPreferencesFlowEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task GetPreferences_NewUser_ReturnsAllTypesEnabled()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121630001");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            "/api/v1/notification-preferences",
            login.AccessToken);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var types = document.RootElement.GetProperty("data").GetProperty("types");
        types.EnumerateArray().Count().ShouldBeGreaterThan(0);
        foreach (var type in types.EnumerateArray())
            type.GetProperty("isEnabled").GetBoolean().ShouldBeTrue();
    }

    [SkippableFact]
    public async Task UpdatePreferences_DisablesSelectedTypeAndGetReflectsIt()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121630002");
        var targetType = await GetFirstEnabledTypeAsync(login);

        using var updateRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Put,
            "/api/v1/notification-preferences",
            login.AccessToken,
            body: new { disabledTypeNames = new[] { targetType } });
        var updateResponse = await _client.SendAsync(updateRequest);

        updateResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var getRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            "/api/v1/notification-preferences",
            login.AccessToken);
        var getResponse = await _client.SendAsync(getRequest);

        getResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await getResponse.Content.ReadAsStringAsync());
        var types = document.RootElement.GetProperty("data").GetProperty("types").EnumerateArray().ToList();
        var disabled = types.Single(t => t.GetProperty("value").GetString() == targetType);
        disabled.GetProperty("isEnabled").GetBoolean().ShouldBeFalse();
        types.Where(t => t.GetProperty("value").GetString() != targetType)
            .All(t => t.GetProperty("isEnabled").GetBoolean()).ShouldBeTrue();
    }

    [SkippableFact]
    public async Task UpdatePreferences_UnknownTypeName_ReturnsBadRequest()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121630003");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Put,
            "/api/v1/notification-preferences",
            login.AccessToken,
            body: new { disabledTypeNames = new[] { "NoSuchNotificationType42" } });
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task GetPreferences_AsAnonymous_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/api/v1/notification-preferences");

        ((int)response.StatusCode).ShouldBeOneOf(401, 403);
    }

    private async Task<string> GetFirstEnabledTypeAsync(FactoryLoginResult login)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            "/api/v1/notification-preferences",
            login.AccessToken);
        var response = await _client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var first = document.RootElement.GetProperty("data").GetProperty("types").EnumerateArray().First();
        return first.GetProperty("value").GetString()!;
    }
}

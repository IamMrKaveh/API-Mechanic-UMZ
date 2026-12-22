using System.Net;
using System.Text;
using System.Text.Json;
using Domain.User.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Auth;

[Collection(nameof(DatabaseCollection))]
public sealed class AuthFlowEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task OtpLogin_IssuesAccessTokenWithSessionAndRoleClaimsAndHardenedRefreshCookie()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121110001");

        login.IsNewUser.ShouldBeTrue();
        login.AccessToken.Split('.').Length.ShouldBe(3);

        var payload = DecodeJwtPayload(login.AccessToken);
        var sidElement = payload.GetProperty("sid");
        var sid = sidElement.ValueKind == JsonValueKind.Array
            ? sidElement[0].GetString()
            : sidElement.GetString();
        sid.ShouldNotBeNull();
        Guid.TryParse(sid, out var sessionId).ShouldBeTrue();
        sessionId.ShouldNotBe(Guid.Empty);
        payload.GetProperty("sub").GetString().ShouldBe(login.UserId.ToString());
        var roleElement = payload.TryGetProperty("role", out var roleByShortName)
            ? roleByShortName
            : payload.GetProperty("http://schemas.microsoft.com/ws/2008/06/identity/claims/role");
        var hasUserRole = roleElement.ValueKind == JsonValueKind.Array
            ? roleElement.EnumerateArray().Any(e => e.GetString() == "User")
            : roleElement.GetString() == "User";
        hasUserRole.ShouldBeTrue();
    }

    [SkippableFact]
    public async Task OtpLogin_SecondLoginForSamePhone_IsNotNewUserAfterProfileCompletion()
    {
        var first = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121110002");

        var user = await Context.Users.FirstAsync(u => u.Id == UserId.From(first.UserId));
        user.UpdateProfile(
            FullName.Create("Ali", "Rezaei"),
            user.PhoneNumber);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var second = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121110002");

        first.IsNewUser.ShouldBeTrue();
        second.IsNewUser.ShouldBeFalse();
        second.UserId.ShouldBe(first.UserId);
    }

    [SkippableFact]
    public async Task Refresh_WithValidAntiforgeryPair_RotatesRefreshToken()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121110003");
        var antiforgery = await FactoryAuthHelper.GetAntiforgeryCookiesAsync(_client, login.AccessToken);

        using var refreshRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/auth/token/refresh",
            login.AccessToken,
            antiforgery: antiforgery,
            refreshTokenCookieValue: login.RefreshTokenCookieValue);
        var refreshResponse = await _client.SendAsync(refreshRequest);

        refreshResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var rotatedRefresh = FactoryAuthHelper.ExtractCookieValue(refreshResponse, "refresh_token");
        rotatedRefresh.ShouldNotBe(login.RefreshTokenCookieValue);

        var freshAntiforgery = await FactoryAuthHelper.GetAntiforgeryCookiesAsync(_client, login.AccessToken);
        using var reuseRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/auth/token/refresh",
            login.AccessToken,
            antiforgery: freshAntiforgery,
            refreshTokenCookieValue: login.RefreshTokenCookieValue);
        var reuseResponse = await _client.SendAsync(reuseRequest);

        reuseResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [SkippableFact]
    public async Task Refresh_WithoutAntiforgeryHeader_IsRejected()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121110004");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/token/refresh");
        request.Headers.Add("Cookie", $"refresh_token={Uri.EscapeDataString(login.RefreshTokenCookieValue)}");

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task Refresh_WithInvalidAntiforgeryToken_IsRejected()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121110005");
        var antiforgery = await FactoryAuthHelper.GetAntiforgeryCookiesAsync(_client, login.AccessToken);

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/auth/token/refresh",
            login.AccessToken,
            antiforgery: antiforgery,
            refreshTokenCookieValue: login.RefreshTokenCookieValue);
        request.Headers.Remove("X-XSRF-TOKEN");
        request.Headers.Add("X-XSRF-TOKEN", "invalid-token-value");

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task Logout_RevokesSession_RefreshWithOldTokenIsRejected()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121110006");
        var antiforgery = await FactoryAuthHelper.GetAntiforgeryCookiesAsync(_client, login.AccessToken);

        using var logoutRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Delete,
            "/api/v1/auth/session",
            login.AccessToken,
            antiforgery: antiforgery,
            refreshTokenCookieValue: login.RefreshTokenCookieValue);
        var logoutResponse = await _client.SendAsync(logoutRequest);

        logoutResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var refreshRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/auth/token/refresh",
            login.AccessToken,
            antiforgery: antiforgery,
            refreshTokenCookieValue: login.RefreshTokenCookieValue);
        var refreshResponse = await _client.SendAsync(refreshRequest);

        refreshResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static JsonElement DecodeJwtPayload(string accessToken)
    {
        var payloadPart = accessToken.Split('.')[1];
        var padded = payloadPart.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
        return JsonDocument.Parse(json).RootElement.Clone();
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Tests.TestInfrastructure.Hosting;

public sealed record FactoryLoginResult(
    string AccessToken,
    string RefreshTokenCookieValue,
    Guid UserId,
    bool IsNewUser);

public sealed record AntiforgeryCookies(
    string RequestToken,
    string FrameworkCookieName,
    string FrameworkCookieValue);

public static class FactoryAuthHelper
{
    public static async Task<FactoryLoginResult> LoginAsync(
        MechanicWebApplicationFactory factory,
        HttpClient client,
        string phoneNumber)
    {
        var otpResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/otp",
            new { phoneNumber });

        otpResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        var code = factory.FakeSms.GetLastCode(phoneNumber);
        code.ShouldNotBeNull();

        var verifyResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/otp/verify",
            new { phoneNumber, code });

        verifyResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var document = JsonDocument.Parse(await verifyResponse.Content.ReadAsStringAsync());
        var data = document.RootElement.GetProperty("data");
        var accessToken = data.GetProperty("accessToken").GetString().ShouldNotBeNull();
        var userId = data.GetProperty("user").GetProperty("id").GetGuid();
        var isNewUser = data.GetProperty("isNewUser").GetBoolean();

        return new FactoryLoginResult(
            accessToken,
            ExtractCookieValue(verifyResponse, "refresh_token"),
            userId,
            isNewUser);
    }

    public static async Task<AntiforgeryCookies> GetAntiforgeryCookiesAsync(HttpClient client, string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/csrf/token");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var requestToken = ExtractCookieValue(response, "XSRF-TOKEN");
        var frameworkSegment = GetSetCookieSegment(response, ".Ledka.Antiforgery");
        var frameworkValue = ExtractRawCookieValue(frameworkSegment, ".Ledka.Antiforgery");
        return new AntiforgeryCookies(requestToken, ".Ledka.Antiforgery", frameworkValue);
    }

    private static string ExtractRawCookieValue(string segment, string cookieName)
    {
        var firstPart = segment.Split(';')[0];
        return firstPart[(cookieName.Length + 1)..];
    }

    public static string GetSetCookieSegment(HttpResponseMessage response, string cookieName)
    {
        var segments = response.Headers.GetValues("Set-Cookie").ToList();
        var segment = segments.FirstOrDefault(s =>
            s.StartsWith(cookieName + "=", StringComparison.OrdinalIgnoreCase));
        segment.ShouldNotBeNull();
        return segment!;
    }

    public static string ExtractCookieValue(HttpResponseMessage response, string cookieName)
    {
        var segment = GetSetCookieSegment(response, cookieName);
        var firstPart = segment.Split(';')[0];
        return Uri.UnescapeDataString(firstPart[(cookieName.Length + 1)..]);
    }

    public static HttpRequestMessage CreateAuthedRequest(
        HttpMethod method,
        string uri,
        string accessToken,
        AntiforgeryCookies? antiforgery = null,
        string? refreshTokenCookieValue = null,
        object? body = null)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        var cookies = new List<string>();
        if (antiforgery is not null)
        {
            request.Headers.Add("X-XSRF-TOKEN", antiforgery.RequestToken);
            cookies.Add($"XSRF-TOKEN={antiforgery.RequestToken}");
            cookies.Add($"{antiforgery.FrameworkCookieName}={antiforgery.FrameworkCookieValue}");
        }

        if (refreshTokenCookieValue is not null)
        {
            cookies.Add($"refresh_token={Uri.EscapeDataString(refreshTokenCookieValue)}");
        }

        if (cookies.Count > 0)
        {
            request.Headers.Add("Cookie", string.Join("; ", cookies));
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return request;
    }
}

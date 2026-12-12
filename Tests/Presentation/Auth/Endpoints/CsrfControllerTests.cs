using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Presentation.Auth.Endpoints;

namespace Tests.Presentation.Auth.Endpoints;

public class CsrfControllerTests
{
    private static CsrfController CreateSut(out string expectedRequestToken)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddAntiforgery();
        var provider = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext { RequestServices = provider };
        httpContext.Request.Scheme = "https";
        httpContext.Request.Method = HttpMethods.Get;

        var antiforgery = provider.GetRequiredService<IAntiforgery>();
        expectedRequestToken = antiforgery.GetAndStoreTokens(httpContext).RequestToken!;

        var controller = new CsrfController(antiforgery);
        controller.ControllerContext.HttpContext = httpContext;
        return controller;
    }

    [Fact]
    public void GetToken_WithRequestToken_AppendsXsrfCookieAndReturns204()
    {
        var controller = CreateSut(out var expectedRequestToken);
        expectedRequestToken.ShouldNotBeNullOrWhiteSpace();

        var result = controller.GetToken();

        result.ShouldBeOfType<NoContentResult>().StatusCode.ShouldBe(StatusCodes.Status204NoContent);

        var cookies = controller.HttpContext.Response.Headers["Set-Cookie"];
        var xsrfCookie = cookies.FirstOrDefault(c => c is not null && c.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal))
            .ShouldNotBeNull();
        xsrfCookie.ShouldContain($"XSRF-TOKEN={expectedRequestToken}");
        xsrfCookie.ToLowerInvariant().ShouldContain("samesite=strict");
        xsrfCookie.ToLowerInvariant().ShouldContain("secure");
        xsrfCookie.ToLowerInvariant().ShouldContain("path=/");
        // SPA JavaScript must read the cookie to echo it as X-XSRF-TOKEN header.
        xsrfCookie.ToLowerInvariant().ShouldNotContain("httponly");
    }
}

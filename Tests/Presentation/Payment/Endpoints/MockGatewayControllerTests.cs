using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Presentation.Payment.Endpoints;

namespace Tests.Presentation.Payment.Endpoints;

public class MockGatewayControllerTests
{
    private static MockGatewayController CreateSut(string environmentName)
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns(environmentName);

        var controller = new MockGatewayController(env, Substitute.For<IMediator>(), Substitute.For<IMapper>());
        controller.ControllerContext.HttpContext = new DefaultHttpContext();
        return controller;
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Index_OutsideDevelopmentAndTesting_ReturnsNotFound(string environmentName)
    {
        var controller = CreateSut(environmentName);

        var result = controller.Index("order-1", 100m);

        result.ShouldBeOfType<NotFoundResult>().StatusCode.ShouldBe(StatusCodes.Status404NotFound);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void Index_InDevelopmentOrTesting_ReturnsHtmlPageWithEncodedOrderId(string environmentName)
    {
        var controller = CreateSut(environmentName);

        var result = controller.Index("<script>alert(1)</script>", 250m);

        var content = result.ShouldBeOfType<ContentResult>();
        content.ContentType.ShouldBe("text/html");
        var body = content.Content.ShouldNotBeNull();
        body.ShouldContain("Mock Payment Gateway");
        body.ShouldNotContain("<script>alert(1)</script>");
    }
}

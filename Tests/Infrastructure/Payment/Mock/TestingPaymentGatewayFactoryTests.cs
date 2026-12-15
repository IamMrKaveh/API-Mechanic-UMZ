using Domain.Order.ValueObjects;
using Infrastructure.Payment.Mock;
using SharedKernel.ValueObjects;

namespace Tests.Infrastructure.Payment.Mock;

public class TestingPaymentGatewayFactoryTests
{
    [Theory]
    [InlineData("zarinpal")]
    [InlineData("ZarinPalSandbox")]
    [InlineData("wallet")]
    [InlineData("")]
    public void GetGateway_WithAnyName_ReturnsMockGateway(string gatewayName)
    {
        var sut = new TestingPaymentGatewayFactory();

        var gateway = sut.GetGateway(gatewayName);

        gateway.ShouldBeOfType<MockPaymentGateway>();
        gateway.GatewayName.ShouldBe("MockGateway");
    }

    [Fact]
    public void GetAvailableGateways_ReturnsOnlyMockGateway()
    {
        var sut = new TestingPaymentGatewayFactory();

        sut.GetAvailableGateways().ShouldBe(["MockGateway"]);
    }

    [Fact]
    public async Task GetGateway_InitiateAndVerify_SucceedsWithoutExternalCall()
    {
        var sut = new TestingPaymentGatewayFactory();
        var gateway = sut.GetGateway("zarinpal");

        var initiation = await gateway.InitiateAsync(
            OrderId.NewId(),
            Money.FromDecimal(50000m),
            "checkout",
            "https://localhost/callback",
            ct: CancellationToken.None);
        var verification = await gateway.VerifyAsync(
            initiation.Authority,
            Money.FromDecimal(50000m),
            CancellationToken.None);

        initiation.Authority.ShouldNotBeNullOrWhiteSpace();
        verification.IsVerified.ShouldBeTrue();
        verification.Fee.ShouldBe(0m);
    }
}

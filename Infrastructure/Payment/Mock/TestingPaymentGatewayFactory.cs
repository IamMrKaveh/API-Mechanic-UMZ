using Application.Payment.Contracts;

namespace Infrastructure.Payment.Mock;

public sealed class TestingPaymentGatewayFactory : IPaymentGatewayFactory
{
    private readonly MockPaymentGateway _gateway = new();

    public IPaymentGateway GetGateway(string gatewayName = "zarinpal") => _gateway;

    public IReadOnlyList<string> GetAvailableGateways() => [_gateway.GatewayName];
}

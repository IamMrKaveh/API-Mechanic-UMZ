using Application.Payment.Contracts;
using Application.Payment.Features.Shared;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;

namespace Tests.TestInfrastructure.Fakes;

public sealed class FakePaymentGateway(string gatewayName) : IPaymentGateway
{
    public string GatewayName => gatewayName;

    public PaymentInitiationResult InitiationResult { get; set; } =
        new("FAKE-AUTHORITY-1", "https://fake-gateway/pay/FAKE-AUTHORITY-1", Guid.Empty);

    public Exception? InitiateException { get; set; }

    public PaymentVerificationResult VerificationResult { get; set; } =
        new(null, true, 999001L, "6037-****", 1000m);

    public Exception? VerifyException { get; set; }

    public List<OrderId> InitiateCalls { get; } = [];

    public List<(string Authority, Money Amount)> VerifyCalls { get; } = [];

    public Task<PaymentInitiationResult> InitiateAsync(
        OrderId orderId,
        Money amount,
        string description,
        string callbackUrl,
        Email? email = null,
        PhoneNumber? phoneNumber = null,
        CancellationToken ct = default)
    {
        InitiateCalls.Add(orderId);
        if (InitiateException is not null)
            throw InitiateException;

        return Task.FromResult(InitiationResult);
    }

    public Task<PaymentVerificationResult> VerifyAsync(
        string authority,
        Money expectedAmount,
        CancellationToken ct = default)
    {
        VerifyCalls.Add((authority, expectedAmount));
        if (VerifyException is not null)
            throw VerifyException;

        return Task.FromResult(VerificationResult);
    }
}

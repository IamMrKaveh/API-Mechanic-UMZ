using Application.Campaign.Contracts;
using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Domain.Order.ValueObjects;
using Application.Order.Features.Commands.CheckoutFromCart.Services;
using SharedKernel.Results;
using Tests.TestInfrastructure.Assertions;

namespace Tests.Application.Order.Features.Commands.CheckoutFromCart.Services;

public class CheckoutPriceValidatorServiceTests
{
    private readonly IEffectivePriceResolver _effectivePriceResolver = Substitute.For<IEffectivePriceResolver>();
    private readonly CheckoutPriceValidatorService _sut;

    public CheckoutPriceValidatorServiceTests()
    {
        _sut = new CheckoutPriceValidatorService(_effectivePriceResolver);
    }

    private void GivenEffectivePrice(OrderItemSnapshot snapshot, decimal unitPrice)
        => _effectivePriceResolver
            .ResolveAsync(
                Arg.Any<IReadOnlyCollection<global::Domain.Variant.ValueObjects.VariantId>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(new Dictionary<global::Domain.Variant.ValueObjects.VariantId, EffectivePrice>
            {
                [snapshot.VariantId] = new EffectivePrice(
                    snapshot.VariantId,
                    unitPrice,
                    unitPrice,
                    null,
                    null,
                    null)
            });

    private static OrderItemSnapshot NewSnapshot(decimal unitPrice) =>
        new OrderItemSnapshotBuilder()
            .WithUnitPrice(unitPrice, "IRT")
            .Build();

    [Fact]
    public async Task ValidateAsync_WhenVariantNoLongerExists_SkipsItemAndSucceeds()
    {
        _effectivePriceResolver
            .ResolveAsync(
                Arg.Any<IReadOnlyCollection<global::Domain.Variant.ValueObjects.VariantId>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(new Dictionary<global::Domain.Variant.ValueObjects.VariantId, EffectivePrice>());

        var result = await _sut.ValidateAsync([NewSnapshot(100_000m)], CancellationToken.None);

        result.ShouldBeSuccess();
    }

    [Fact]
    public async Task ValidateAsync_WhenPricesMatch_Succeeds()
    {
        var snapshot = NewSnapshot(100_000m);
        GivenEffectivePrice(snapshot, 100_000m);

        var result = await _sut.ValidateAsync([snapshot], CancellationToken.None);

        result.ShouldBeSuccess();
    }

    [Fact]
    public async Task ValidateAsync_WhenPriceDriftIsWithinTolerance_Succeeds()
    {
        var snapshot = NewSnapshot(100_000m);
        GivenEffectivePrice(snapshot, 100_001m);

        var result = await _sut.ValidateAsync([snapshot], CancellationToken.None);

        result.ShouldBeSuccess();
    }

    [Fact]
    public async Task ValidateAsync_WhenPriceChangedBeyondTolerance_ReturnsFailure()
    {
        var snapshot = NewSnapshot(100_000m);
        GivenEffectivePrice(snapshot, 120_000m);

        var result = await _sut.ValidateAsync([snapshot], CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Failure);
    }

    [Fact]
    public async Task ValidateAsync_WhenAnyItemChanged_ReturnsFailure()
    {
        var steady = NewSnapshot(50_000m);
        var changed = NewSnapshot(50_000m);
        _effectivePriceResolver
            .ResolveAsync(
                Arg.Any<IReadOnlyCollection<global::Domain.Variant.ValueObjects.VariantId>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>())
            .Returns(new Dictionary<global::Domain.Variant.ValueObjects.VariantId, EffectivePrice>
            {
                [steady.VariantId] = new EffectivePrice(steady.VariantId, 50_000m, 50_000m, null, null, null),
                [changed.VariantId] = new EffectivePrice(changed.VariantId, 60_000m, 60_000m, null, null, null)
            });

        var result = await _sut.ValidateAsync([steady, changed], CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Failure);
    }

    [Fact]
    public async Task ValidateAsync_WhenItemsAreEmpty_SucceedsWithoutRepositoryCall()
    {
        var result = await _sut.ValidateAsync([], CancellationToken.None);

        result.ShouldBeSuccess();
        await _effectivePriceResolver.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default, default);
    }
}

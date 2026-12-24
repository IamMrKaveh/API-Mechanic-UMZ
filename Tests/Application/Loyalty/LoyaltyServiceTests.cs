using Application.Loyalty.Contracts;
using Application.Loyalty.Features.Shared;
using Application.Loyalty.Options;
using Application.Loyalty.Services;
using Domain.Loyalty.Aggregates;
using Domain.Loyalty.Entities;
using Domain.Loyalty.Enums;
using Domain.Loyalty.Interfaces;
using Domain.Loyalty.Services;
using Microsoft.Extensions.Options;
using SharedContracts.FeatureManagement;

namespace Tests.Application.Loyalty;

public class LoyaltyServiceTests : HandlerTestBase
{
    private static readonly DateTime Now = new(2026, 12, 23, 9, 0, 0, DateTimeKind.Utc);

    private readonly ILoyaltyRepository _repository = Substitute.For<ILoyaltyRepository>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();
    private readonly List<LoyaltyEntry> _stored = [];

    public LoyaltyServiceTests()
    {
        SetUtcNow(Now);
        _features.IsEnabledAsync(FeatureFlags.Loyalty).Returns(true);
        _repository.ListByUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => (IReadOnlyList<LoyaltyEntry>)_stored.ToList());
        _repository.ListByOrderAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => (IReadOnlyList<LoyaltyEntry>)_stored
                .Where(e => e.OrderId == ci.Arg<Guid>())
                .ToList());
        _repository.ExistsAsync(Arg.Any<LoyaltyEntryReason>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => _stored.Any(e =>
                e.Reason == ci.Arg<LoyaltyEntryReason>() && e.Reference == ci.Arg<string>()));
        _repository.AddAsync(Arg.Do<LoyaltyEntry>(e => _stored.Add(e)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _repository.AddRangeAsync(Arg.Do<IEnumerable<LoyaltyEntry>>(e => _stored.AddRange(e)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _repository.ListTiersAsync(Arg.Any<CancellationToken>()).Returns([]);
        _repository.GetEligibleSpendAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);
    }

    private LoyaltyService CreateService() => new(
        _repository,
        UnitOfWork,
        _features,
        DateTimeProvider,
        Options.Create(new LoyaltyOptions()));

    [Fact]
    public async Task EarnForOrder_RepeatedPaidEventAppliesOnce()
    {
        var userId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var service = CreateService();

        await service.EarnForOrderAsync(orderId, userId, 500_000m, CancellationToken.None);
        await service.EarnForOrderAsync(orderId, userId, 500_000m, CancellationToken.None);

        _stored.Count(e => e.Reason == LoyaltyEntryReason.Earn).ShouldBe(1);
        _stored.Single(e => e.Reason == LoyaltyEntryReason.Earn).Points.ShouldBe(500);
    }

    [Fact]
    public async Task EarnForOrder_PointsStayPendingUntilRelease()
    {
        var userId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var service = CreateService();

        await service.EarnForOrderAsync(orderId, userId, 500_000m, CancellationToken.None);

        LoyaltyLedger.Available(_stored).ShouldBe(0);
        LoyaltyLedger.Pending(_stored).ShouldBe(500);
    }

    [Fact]
    public async Task ReleaseForOrder_MovesPendingPointsToAvailableOnce()
    {
        var userId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var service = CreateService();

        await service.EarnForOrderAsync(orderId, userId, 500_000m, CancellationToken.None);
        await service.ReleaseForOrderAsync(orderId, CancellationToken.None);
        await service.ReleaseForOrderAsync(orderId, CancellationToken.None);

        LoyaltyLedger.Available(_stored).ShouldBe(500);
        LoyaltyLedger.Pending(_stored).ShouldBe(0);
    }

    [Fact]
    public async Task Redeem_RefusesWhenTheBalanceIsNotEnough()
    {
        var userId = Guid.NewGuid();
        var service = CreateService();

        var result = await service.RedeemAsync(userId, Guid.NewGuid(), 100, 1_000_000m, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        _stored.ShouldBeEmpty();
    }

    [Fact]
    public async Task Redeem_NeverTakesTheBalanceBelowZero()
    {
        var userId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var service = CreateService();

        await service.EarnForOrderAsync(orderId, userId, 100_000m, CancellationToken.None);
        await service.ReleaseForOrderAsync(orderId, CancellationToken.None);

        var result = await service.RedeemAsync(userId, Guid.NewGuid(), 50, 1_000_000m, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        LoyaltyLedger.Available(_stored).ShouldBe(50);
    }

    [Fact]
    public async Task Redeem_IsCappedByTheConfiguredPercentage()
    {
        var userId = Guid.NewGuid();
        var service = CreateService();

        await service.EarnForOrderAsync(Guid.NewGuid(), userId, 5_000_000m, CancellationToken.None);
        await service.ReleaseForOrderAsync(_stored.First().OrderId!.Value, CancellationToken.None);

        var preview = await service.PreviewRedemptionAsync(userId, 5_000, 100_000m, CancellationToken.None);

        preview.IsSuccess.ShouldBeTrue();
        preview.Value.Points.ShouldBe(20);
        preview.Value.Amount.ShouldBe(20_000m);
    }

    [Fact]
    public async Task ReverseForOrder_PartialReturnReversesProportionally()
    {
        var userId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var service = CreateService();

        await service.EarnForOrderAsync(orderId, userId, 400_000m, CancellationToken.None);
        await service.ReleaseForOrderAsync(orderId, CancellationToken.None);

        await service.ReverseForOrderAsync(orderId, 0.25m, CancellationToken.None);

        LoyaltyLedger.Available(_stored).ShouldBe(300);
        LoyaltyLedger.Pending(_stored).ShouldBe(0);
    }

    [Fact]
    public async Task ReverseForOrder_FullReturnReversesEverything()
    {
        var userId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var service = CreateService();

        await service.EarnForOrderAsync(orderId, userId, 400_000m, CancellationToken.None);

        await service.ReverseForOrderAsync(orderId, 1m, CancellationToken.None);

        LoyaltyLedger.Pending(_stored).ShouldBe(0);
        LoyaltyLedger.Available(_stored).ShouldBe(0);
    }

    [Fact]
    public async Task ReleaseRedemption_GivesTheReservedPointsBack()
    {
        var userId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var service = CreateService();

        await service.EarnForOrderAsync(Guid.NewGuid(), userId, 500_000m, CancellationToken.None);
        await service.ReleaseForOrderAsync(_stored.First().OrderId!.Value, CancellationToken.None);

        var redemption = await service.RedeemAsync(userId, orderId, 100, 1_000_000m, CancellationToken.None);
        redemption.IsSuccess.ShouldBeTrue();
        LoyaltyLedger.Available(_stored).ShouldBe(400);

        await service.ReleaseRedemptionAsync(orderId, CancellationToken.None);

        LoyaltyLedger.Available(_stored).ShouldBe(500);
    }

    [Fact]
    public async Task Expire_RemovesOnlyTheExpiredEntries()
    {
        var userId = Guid.NewGuid();
        var service = CreateService();

        _stored.Add(LoyaltyEntry.Create(
            userId, LoyaltyEntryReason.Release, "old", PointsBucket.Available, 200, Now.AddDays(-400),
            expiresAt: Now.AddDays(-1)));
        _stored.Add(LoyaltyEntry.Create(
            userId, LoyaltyEntryReason.Release, "fresh", PointsBucket.Available, 100, Now,
            expiresAt: Now.AddDays(30)));

        await service.ExpireAsync(userId, CancellationToken.None);

        LoyaltyLedger.Available(_stored).ShouldBe(100);
    }

    [Fact]
    public async Task Adjust_RefusesToMakeTheBalanceNegative()
    {
        var service = CreateService();

        var result = await service.AdjustAsync(Guid.NewGuid(), -50, "کسر دستی", CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Adjust_RequiresAReason()
    {
        var service = CreateService();

        var result = await service.AdjustAsync(Guid.NewGuid(), 50, string.Empty, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Adjust_AddsPointsWithAReason()
    {
        var userId = Guid.NewGuid();
        var service = CreateService();

        var result = await service.AdjustAsync(userId, 250, "جبران خطا", CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        LoyaltyLedger.Available(_stored).ShouldBe(250);
    }

    [Fact]
    public async Task EarlyAccess_IsZeroWithoutATier()
    {
        var service = CreateService();

        (await service.GetEarlyAccessHoursAsync(Guid.NewGuid(), CancellationToken.None)).ShouldBe(0);
    }

    [Fact]
    public async Task EarlyAccess_FollowsTheTierOfTheRollingSpend()
    {
        var userId = Guid.NewGuid();
        _repository.ListTiersAsync(Arg.Any<CancellationToken>()).Returns(
        [
            LoyaltyTier.Create("نقره‌ای", 1_000_000m, 1.2m, false, 0, Now),
            LoyaltyTier.Create("طلایی", 5_000_000m, 1.5m, true, 12, Now)
        ]);
        _repository.GetEligibleSpendAsync(userId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(6_000_000m);

        var service = CreateService();

        (await service.GetEarlyAccessHoursAsync(userId, CancellationToken.None)).ShouldBe(12);
        (await service.HasFreeShippingAsync(userId, CancellationToken.None)).ShouldBeTrue();
    }

    [Fact]
    public async Task FlagOff_DisablesEveryLoyaltyEffect()
    {
        _features.IsEnabledAsync(FeatureFlags.Loyalty).Returns(false);
        var service = CreateService();

        await service.EarnForOrderAsync(Guid.NewGuid(), Guid.NewGuid(), 500_000m, CancellationToken.None);

        _stored.ShouldBeEmpty();
        (await service.GetEarlyAccessHoursAsync(Guid.NewGuid(), CancellationToken.None)).ShouldBe(0);
        (await service.HasFreeShippingAsync(Guid.NewGuid(), CancellationToken.None)).ShouldBeFalse();
    }
}

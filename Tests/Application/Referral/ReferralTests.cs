using Application.Common.Events;
using Application.Referral.EventHandlers;
using CreditWalletCommand = Application.Wallet.Features.Commands.CreditWallet.CreditWalletCommand;
using WalletAggregate = Domain.Wallet.Aggregates.Wallet;
using Application.Referral.Options;
using Domain.Order.Events;
using Domain.Order.ValueObjects;
using Domain.Payment.ValueObjects;
using Domain.Referral.Aggregates;
using Domain.Referral.Enums;
using Domain.Referral.Interfaces;
using Domain.Referral.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Aggregates;
using Domain.Wallet.Interfaces;
using Domain.Wallet.ValueObjects;
using Microsoft.Extensions.Options;
using SharedContracts.FeatureManagement;

namespace Tests.Application.Referral;

public class ReferralTests : HandlerTestBase
{
    private readonly IReferralRepository _referrals = Substitute.For<IReferralRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IWalletRepository _wallets = Substitute.For<IWalletRepository>();
    private readonly IWalletFraudAlertRepository _alerts = Substitute.For<IWalletFraudAlertRepository>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();

    public ReferralTests()
    {
        _features.IsEnabledAsync(FeatureFlags.ReferralProgram).Returns(true);
        _mediator.Send(Arg.Any<CreditWalletCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ServiceResult<Unit>.Success(Unit.Value)));
    }

    private OrderPaidReferralHandler CreateHandler() => new(
        _referrals, _users, _wallets, _alerts, _mediator, UnitOfWork,
        _features, DateTimeProvider, Options.Create(new ReferralOptions()));

    private static OrderPaidEvent PaidEvent(UserId userId, Guid? orderId = null) => new(
        OrderId.From(orderId ?? Guid.NewGuid()),
        OrderNumber.Create("ORD-1405-0001"),
        userId,
        PaymentTransactionId.NewId(),
        100_000m,
        "IRT");

    [Fact]
    public void ReferralCode_Generate_IsEightCharsWithoutAmbiguousLetters()
    {
        var code = ReferralCode.Generate().Value;

        code.Length.ShouldBe(8);
        code.Any(c => "0O1I".Contains(c)).ShouldBeFalse();
        ReferralCode.Create(code).Value.ShouldBe(code);
    }

    [Fact]
    public void ReferralRelation_SelfReferral_Throws()
    {
        var id = UserId.NewId();
        Should.Throw<global::SharedKernel.Exceptions.DomainException>(() => ReferralRelation.Create(id, id, "ABCDEFGH", TestClock.UtcNow));
    }

    [Fact]
    public async Task OrderPaid_WhenSamePhone_HoldsRewardAndRaisesFraudAlert()
    {
        var phone = PhoneNumber.Create("09121234567");
        var referrer = new UserBuilder().WithPhoneNumber(phone).Build();
        var referee = new UserBuilder().WithPhoneNumber(phone).Build();
        var relation = ReferralRelation.Create(referrer.Id, referee.Id, "ABCDEFGH", TestClock.UtcNow);
        _referrals.GetByRefereeUserIdAsync(referee.Id, Arg.Any<CancellationToken>()).Returns(relation);
        _users.GetByIdAsync(referrer.Id, Arg.Any<CancellationToken>()).Returns(referrer);
        _users.GetByIdAsync(referee.Id, Arg.Any<CancellationToken>()).Returns(referee);
        _wallets.GetByUserIdAsync(referrer.Id, Arg.Any<CancellationToken>())
            .Returns(WalletAggregate.Create(referrer.Id, TestClock.UtcNow, "IRR"));

        await CreateHandler().Handle(
            new DomainEventNotification<OrderPaidEvent>(PaidEvent(referee.Id)), CancellationToken.None);

        relation.Status.ShouldBe(ReferralStatus.Held);
        await _alerts.Received(1).AddAsync(Arg.Any<WalletFraudAlert>(), Arg.Any<CancellationToken>());
        await _mediator.DidNotReceive().Send(
            Arg.Any<CreditWalletCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OrderPaid_WhenAlreadyRewarded_IsIdempotent()
    {
        var referrer = new UserBuilder().WithPhoneNumber(PhoneNumber.Create("09121111111")).Build();
        var referee = new UserBuilder().WithPhoneNumber(PhoneNumber.Create("09122222222")).Build();
        var relation = ReferralRelation.Create(referrer.Id, referee.Id, "ABCDEFGH", TestClock.UtcNow);
        relation.MarkRewarded(OrderId.NewId(), 50000m, 25000m, TestClock.UtcNow);
        _referrals.GetByRefereeUserIdAsync(referee.Id, Arg.Any<CancellationToken>()).Returns(relation);

        await CreateHandler().Handle(
            new DomainEventNotification<OrderPaidEvent>(PaidEvent(referee.Id)), CancellationToken.None);

        await _mediator.DidNotReceive().Send(
            Arg.Any<CreditWalletCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OrderPaid_WhenMonthlyCapReached_HoldsWithoutReward()
    {
        var referrer = new UserBuilder().WithPhoneNumber(PhoneNumber.Create("09121111111")).Build();
        var referee = new UserBuilder().WithPhoneNumber(PhoneNumber.Create("09122222222")).Build();
        var relation = ReferralRelation.Create(referrer.Id, referee.Id, "ABCDEFGH", TestClock.UtcNow);
        _referrals.GetByRefereeUserIdAsync(referee.Id, Arg.Any<CancellationToken>()).Returns(relation);
        _users.GetByIdAsync(referrer.Id, Arg.Any<CancellationToken>()).Returns(referrer);
        _users.GetByIdAsync(referee.Id, Arg.Any<CancellationToken>()).Returns(referee);
        _referrals.CountRewardedSinceAsync(referrer.Id, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(5);

        await CreateHandler().Handle(
            new DomainEventNotification<OrderPaidEvent>(PaidEvent(referee.Id)), CancellationToken.None);

        relation.Status.ShouldBe(ReferralStatus.Held);
        relation.HoldReason.ShouldBe("MonthlyCapExceeded");
        await _mediator.DidNotReceive().Send(
            Arg.Any<CreditWalletCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OrderPaid_WhenFlagOff_DoesNothing()
    {
        _features.IsEnabledAsync(FeatureFlags.ReferralProgram).Returns(false);
        var relation = ReferralRelation.Create(UserId.NewId(), UserId.NewId(), "ABCDEFGH", TestClock.UtcNow);
        _referrals.GetByRefereeUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(relation);

        await CreateHandler().Handle(
            new DomainEventNotification<OrderPaidEvent>(PaidEvent(UserId.NewId())), CancellationToken.None);

        await _referrals.DidNotReceive().GetByRefereeUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>());
    }
}

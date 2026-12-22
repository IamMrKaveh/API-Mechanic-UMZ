using Application.Common.Events;
using Application.GiftCard.EventHandlers;
using Application.GiftCard.Features.Commands.RedeemGiftCard;
using Application.GiftCard.Options;
using Application.GiftCard.Services;
using Application.Security.Contracts;
using Domain.GiftCard.Enums;
using Domain.GiftCard.Interfaces;
using Domain.Order.Events;
using Domain.Order.Interfaces;
using Domain.Order.ValueObjects;
using Domain.Payment.ValueObjects;
using Domain.Product.Interfaces;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using SharedContracts.FeatureManagement;
using GiftCardEntity = Domain.GiftCard.Aggregates.GiftCard;
using CreditWalletCommand = Application.Wallet.Features.Commands.CreditWallet.CreditWalletCommand;
using ProductId = global::Domain.Product.ValueObjects.ProductId;
using INotificationService = global::Application.Notification.Contracts.INotificationService;
using IEmailService = global::Application.Notification.Contracts.IEmailService;

namespace Tests.Application.GiftCards;

public class GiftCardTests : HandlerTestBase
{
    private readonly IGiftCardRepository _cards = Substitute.For<IGiftCardRepository>();
    private readonly IRateLimitService _rateLimit = Substitute.For<IRateLimitService>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly IDistributedLock _lock = Substitute.For<IDistributedLock>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();
    private readonly GiftCardCodeService _codeService = new(Options.Create(new GiftCardOptions { HmacKey = "test-key" }));

    public GiftCardTests()
    {
        _features.IsEnabledAsync(FeatureFlags.GiftCards).Returns(true);
        _rateLimit.IsLimitedAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromResult((false, (TimeSpan?)null)));
        _lock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ILockHandle?>(new FakeLockHandle("giftcard", true)));
        _mediator.Send(Arg.Any<CreditWalletCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ServiceResult<Unit>.Success(Unit.Value)));
    }

    private RedeemGiftCardHandler CreateRedeemHandler() => new(
        _cards, _codeService, _rateLimit, CurrentUserService, _mediator,
        _lock, _features, DateTimeProvider, Options.Create(new GiftCardOptions()));

    private static GiftCardEntity CreateCard(DateTime? expiresAt = null, decimal amount = 100_000m)
        => GiftCardEntity.Issue("hash-1", OrderId.NewId(), ProductId.NewId(),
            amount, TestClock.UtcNow, expiresAt ?? TestClock.UtcNow.AddYears(1));

    [Fact]
    public void GiftCard_Transitions_AreEnforced()
    {
        var card = CreateCard();
        card.Redeem(UserId.NewId(), TestClock.UtcNow);
        card.Status.ShouldBe(GiftCardStatus.Redeemed);
        Should.Throw<global::SharedKernel.Exceptions.DomainException>(() =>
            card.Redeem(UserId.NewId(), TestClock.UtcNow));

        var voided = CreateCard();
        voided.Void(TestClock.UtcNow);
        voided.Status.ShouldBe(GiftCardStatus.Voided);

        var expired = CreateCard();
        expired.Expire(TestClock.UtcNow.AddYears(2));
        expired.Status.ShouldBe(GiftCardStatus.Expired);
    }

    [Fact]
    public void GiftCardCode_HasSixteenCharsAndHashIsStable()
    {
        var code = _codeService.Generate();

        GiftCardCodeService.IsValidFormat(code).ShouldBeTrue();
        GiftCardCodeService.Normalize(code).Length.ShouldBe(16);
        _codeService.Hash(code).ShouldBe(_codeService.Hash(code.ToLowerInvariant()));
    }

    [Fact]
    public async Task Redeem_WhenValid_CreditsWalletAndMarksRedeemed()
    {
        var userId = UserId.NewId();
        CurrentUserService.UserId.Returns(userId.Value);
        CurrentUserService.IpAddress.Returns("127.0.0.1");
        var code = _codeService.Generate();
        var card = GiftCardEntity.Issue(_codeService.Hash(code), OrderId.NewId(),
            ProductId.NewId(), 50_000m, TestClock.UtcNow, TestClock.UtcNow.AddYears(1));
        _cards.GetByCodeHashAsync(_codeService.Hash(code), Arg.Any<CancellationToken>()).Returns(card);

        var result = await CreateRedeemHandler().Handle(new RedeemGiftCardCommand(code), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull().Amount.ShouldBe(50_000m);
        card.Status.ShouldBe(GiftCardStatus.Redeemed);
        await _mediator.Received(1).Send(
            Arg.Is<CreditWalletCommand>(c => c != null && c.ReferenceId == card.Id.Value.ToString() && c.Amount == 50_000m),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Redeem_WhenAlreadyUsed_ReturnsUniformErrorAndDoesNotCredit()
    {
        var userId = UserId.NewId();
        CurrentUserService.UserId.Returns(userId.Value);
        CurrentUserService.IpAddress.Returns("127.0.0.1");
        var code = _codeService.Generate();
        var card = GiftCardEntity.Issue(_codeService.Hash(code), OrderId.NewId(),
            ProductId.NewId(), 50_000m, TestClock.UtcNow, TestClock.UtcNow.AddYears(1));
        card.Redeem(UserId.NewId(), TestClock.UtcNow);
        _cards.GetByCodeHashAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(card);

        var result = await CreateRedeemHandler().Handle(new RedeemGiftCardCommand(code), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("کد هدیه نامعتبر یا غیرقابل استفاده است.");
        await _mediator.DidNotReceive().Send(Arg.Any<CreditWalletCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Redeem_WhenRateLimited_ReturnsRateLimitFailure()
    {
        CurrentUserService.UserId.Returns(Guid.NewGuid());
        _rateLimit.IsLimitedAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromResult((true, (TimeSpan?)TimeSpan.FromMinutes(5))));

        var result = await CreateRedeemHandler().Handle(new RedeemGiftCardCommand("AAAA-BBBB-CCCC-DDDD"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.RateLimitExceeded);
    }

    [Fact]
    public async Task IssueOnOrderPaid_WhenAlreadyIssued_IsIdempotent()
    {
        var handler = new IssueGiftCardsOnOrderPaidHandler(
            _cards, Substitute.For<IOrderRepository>(), Substitute.For<IProductRepository>(),
            Substitute.For<IUserRepository>(), Substitute.For<INotificationService>(),
            Substitute.For<IEmailService>(), _codeService,
            UnitOfWork, _features, DateTimeProvider, Options.Create(new GiftCardOptions()));
        var orderId = OrderId.NewId();
        _cards.ExistsForOrderAsync(orderId, Arg.Any<CancellationToken>()).Returns(true);

        await handler.Handle(new DomainEventNotification<OrderPaidEvent>(new OrderPaidEvent(
            orderId, OrderNumber.Create("ORD-1"), UserId.NewId(), PaymentTransactionId.NewId(), 100m, "IRT")),
            CancellationToken.None);

        await _cards.DidNotReceive().AddAsync(Arg.Any<GiftCardEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VoidOnOrderCancelled_VoidsIssuedOnly()
    {
        var orderId = OrderId.NewId();
        var issued = GiftCardEntity.Issue("h1", orderId, ProductId.NewId(),
            100m, TestClock.UtcNow, TestClock.UtcNow.AddYears(1));
        var redeemed = GiftCardEntity.Issue("h2", orderId, ProductId.NewId(),
            100m, TestClock.UtcNow, TestClock.UtcNow.AddYears(1));
        redeemed.Redeem(UserId.NewId(), TestClock.UtcNow);
        _cards.ListByOrderAsync(orderId, Arg.Any<CancellationToken>()).Returns([issued, redeemed]);
        var handler = new VoidGiftCardsOnOrderCancelledHandler(_cards, AuditService, UnitOfWork, _features);

        await handler.Handle(new DomainEventNotification<OrderCancelledEvent>(new OrderCancelledEvent(
            orderId, OrderNumber.Create("ORD-1"), UserId.NewId(), "cancel", true)), CancellationToken.None);

        issued.Status.ShouldBe(GiftCardStatus.Voided);
        redeemed.Status.ShouldBe(GiftCardStatus.Redeemed);
    }
}

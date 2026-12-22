using Application.Cart.Features.Commands.ProcessCartRecoveryBatch;
using Application.Cart.Features.Queries.GetEligibleCartsForRecovery;
using Application.Cart.Features.Shared;
using Application.Cart.Options;
using Application.Communication.Contracts;
using Application.Notification.Contracts;
using Domain.Cart.Aggregates;
using Domain.Cart.Enum;
using Domain.Cart.Interfaces;
using Domain.Cart.ValueObjects;
using Domain.Discount.Interfaces;
using Domain.Notification.ValueObjects;
using Domain.Product.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;
using Microsoft.Extensions.Options;
using SharedKernel.Models;
using SharedKernel.ValueObjects;
using CartAggregate = Domain.Cart.Aggregates.Cart;
using UserAggregate = Domain.User.Aggregates.User;
using DiscountCodeAggregate = Domain.Discount.Aggregates.DiscountCode;
using FeatureFlags = SharedContracts.FeatureManagement.FeatureFlags;

namespace Tests.Application.Cart.Features;

public class ProcessCartRecoveryBatchHandlerTests : HandlerTestBase
{
    private readonly ISender _sender = Substitute.For<ISender>();
    private readonly ICartRepository _cartRepository = Substitute.For<ICartRepository>();
    private readonly ICartRecoveryJourneyRepository _journeyRepository = Substitute.For<ICartRecoveryJourneyRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IDiscountRepository _discountRepository = Substitute.For<IDiscountRepository>();
    private readonly INotificationService _notificationService = Substitute.For<INotificationService>();
    private readonly IEmailService _emailService = Substitute.For<IEmailService>();
    private readonly ISmsService _smsService = Substitute.For<ISmsService>();
    private readonly IIdempotencyService _idempotency = Substitute.For<IIdempotencyService>();
    private readonly IFeatureManager _featureManager = Substitute.For<IFeatureManager>();

    private readonly UserAggregate _user;
    private readonly CartAggregate _cart;
    private readonly CartRecoveryJourney _journey;

    public ProcessCartRecoveryBatchHandlerTests()
    {
        var phone = PhoneNumber.Create("09121234567");
        _user = new UserBuilder()
            .WithEmail("cart@example.com")
            .WithPhoneNumber(phone)
            .Build();
        _cart = CartAggregate.CreateForUser(_user.Id, TestClock.UtcNow.AddHours(-50));
        _cart.AddItem(
            VariantId.NewId(),
            ProductId.NewId(),
            ProductName.Create("کالا"),
            Sku.Create("SKU-1"),
            Money.Create(100_000m),
            Money.Create(120_000m),
            1,
            TestClock.UtcNow.AddHours(-50));
        _journey = CartRecoveryJourney.Create(_cart.Id, _user.Id, TestClock.UtcNow.AddHours(-50));

        _featureManager.IsEnabledAsync(FeatureFlags.AbandonedCartRecovery)
            .Returns(true);
        _cartRepository.FindByIdAsync(_cart.Id, Arg.Any<CancellationToken>()).Returns(_cart);
        _userRepository.GetByIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(_user);
        _journeyRepository.GetActiveByCartIdAsync(_cart.Id, Arg.Any<CancellationToken>()).Returns(_journey);
        _journeyRepository.HasJourneySinceAsync(_user.Id, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _notificationService.IsChannelEnabledAsync(_user.Id, NotificationChannel.Email, Arg.Any<CancellationToken>())
            .Returns(true);
        _notificationService.IsChannelEnabledAsync(_user.Id, NotificationChannel.Sms, Arg.Any<CancellationToken>())
            .Returns(false);
        _emailService.SendEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _smsService.SendSmsAsync(Arg.Any<PhoneNumber>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _idempotency.HasBeenProcessedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        _discountRepository.GetByCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((DiscountCodeAggregate?)null);
    }

    private void SetupCandidates(params EligibleCartDto[] candidates)
    {
        var page = new PaginatedResult<EligibleCartDto>(candidates, candidates.Length, 1, 200);
        _sender.Send(Arg.Any<GetEligibleCartsForRecoveryQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ServiceResult<PaginatedResult<EligibleCartDto>>.Success(page)));
    }

    private ProcessCartRecoveryBatchHandler CreateHandler() => new(
        _sender,
        _cartRepository,
        _journeyRepository,
        _userRepository,
        _discountRepository,
        _notificationService,
        _emailService,
        _smsService,
        _idempotency,
        UnitOfWork,
        DateTimeProvider,
        _featureManager,
        Options.Create(new CartRecoveryOptions()));

    private EligibleCartDto Candidate() => new()
    {
        CartId = _cart.Id.Value,
        UserId = _user.Id.Value,
        LastActivityAt = _cart.UpdatedAt ?? _cart.CreatedAt
    };

    [Fact]
    public async Task Handle_WhenFlagIsOff_SendsNothing()
    {
        SetUtcNow(TestClock.UtcNow);
        _featureManager.IsEnabledAsync(FeatureFlags.AbandonedCartRecovery)
            .Returns(false);
        SetupCandidates(Candidate());

        var result = await CreateHandler().Handle(new ProcessCartRecoveryBatchCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Candidates.ShouldBe(0);
        await _sender.DidNotReceive().Send(Arg.Any<GetEligibleCartsForRecoveryQuery>(), Arg.Any<CancellationToken>());
        await _notificationService.DidNotReceive().CreateNotificationAsync(
            Arg.Any<UserId>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AfterNotificationThreshold_CreatesJourneyAndSendsNotificationOnce()
    {
        var now = _cart.UpdatedAt!.Value.AddMinutes(61);
        SetUtcNow(now);
        SetupCandidates(Candidate());
        _journeyRepository.GetActiveByCartIdAsync(_cart.Id, Arg.Any<CancellationToken>())
            .Returns((CartRecoveryJourney?)null);

        var result = await CreateHandler().Handle(new ProcessCartRecoveryBatchCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull().NotificationsSent.ShouldBe(1);
        await _journeyRepository.Received(1).AddAsync(
            Arg.Is<CartRecoveryJourney>(j => j != null && j.CartId == _cart.Id && j.UserId == _user.Id),
            Arg.Any<CancellationToken>());
        await _notificationService.Received(1).CreateNotificationAsync(
            _user.Id,
            Arg.Any<string>(),
            Arg.Any<string>(),
            NotificationType.CartRecovery.Value,
            "/cart",
            Arg.Any<Guid?>(),
            nameof(CartRecoveryJourney),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenNotificationAlreadyProcessed_DoesNotSendDuplicate()
    {
        SetUtcNow(_cart.UpdatedAt!.Value.AddMinutes(61));
        SetupCandidates(Candidate());
        _journeyRepository.GetActiveByCartIdAsync(_cart.Id, Arg.Any<CancellationToken>())
            .Returns((CartRecoveryJourney?)null);
        _idempotency.HasBeenProcessedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await CreateHandler().Handle(new ProcessCartRecoveryBatchCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        await _notificationService.DidNotReceive().CreateNotificationAsync(
            Arg.Any<UserId>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AtSmsStageWithoutConsent_SkipsSmsAndDoesNotSend()
    {
        var now = _cart.UpdatedAt!.Value.AddHours(25);
        SetUtcNow(now);
        _journey.MarkNotified(now.AddHours(-24));
        SetupCandidates(Candidate());
        _notificationService.IsChannelEnabledAsync(_user.Id, NotificationChannel.Sms, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await CreateHandler().Handle(new ProcessCartRecoveryBatchCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.SmsSkipped.ShouldBe(1);
        result.Value.SmsSent.ShouldBe(0);
        _journey.SmsSkippedAt.ShouldNotBeNull();
        await _smsService.DidNotReceive().SendSmsAsync(
            Arg.Any<PhoneNumber>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AtSmsStageWithConsent_SendsSms()
    {
        var now = _cart.UpdatedAt!.Value.AddHours(25);
        SetUtcNow(now);
        _journey.MarkNotified(now.AddHours(-24));
        SetupCandidates(Candidate());
        _notificationService.IsChannelEnabledAsync(_user.Id, NotificationChannel.Sms, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await CreateHandler().Handle(new ProcessCartRecoveryBatchCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.SmsSent.ShouldBe(1);
        _journey.SmsSentAt.ShouldNotBeNull();
        await _smsService.Received(1).SendSmsAsync(
            _user.PhoneNumber!, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCartIsEmpty_CancelsJourney()
    {
        SetUtcNow(_cart.UpdatedAt!.Value.AddHours(49));
        _cart.Clear(TestClock.UtcNow);
        SetupCandidates(Candidate());

        var result = await CreateHandler().Handle(new ProcessCartRecoveryBatchCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Cancelled.ShouldBe(1);
        _journey.Status.ShouldBe(CartRecoveryJourneyStatus.Cancelled);
    }

    [Fact]
    public async Task Handle_AtDiscountStage_IssuesOneTimeDiscountAndCompletesJourney()
    {
        var now = _cart.UpdatedAt!.Value.AddHours(49);
        SetUtcNow(now);
        _journey.MarkNotified(now.AddHours(-48));
        _journey.MarkSmsSent(now.AddHours(-24));
        SetupCandidates(Candidate());
        DiscountCodeAggregate? added = null;
        _discountRepository.AddAsync(Arg.Do<DiscountCodeAggregate>((DiscountCodeAggregate d) => added = d), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var result = await CreateHandler().Handle(new ProcessCartRecoveryBatchCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.DiscountsIssued.ShouldBe(1);
        added.ShouldNotBeNull();
        added!.UsageLimit.ShouldBe(1);
        added.Restrictions.Count.ShouldBe(2);
        added.ExpiresAt.ShouldBe(now.AddHours(48));
        _journey.Status.ShouldBe(CartRecoveryJourneyStatus.Completed);
        _journey.DiscountIssuedAt.ShouldNotBeNull();
    }
}

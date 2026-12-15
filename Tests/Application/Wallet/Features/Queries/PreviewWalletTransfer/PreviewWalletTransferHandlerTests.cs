using Application.Wallet.Features.Queries.PreviewWalletTransfer;
using Application.Wallet.Options;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Interfaces;
using Microsoft.Extensions.Options;
using Users = Domain.User.Aggregates.User;
using Wallets = Domain.Wallet.Aggregates.Wallet;

namespace Tests.Application.Wallet.Features.Queries.PreviewWalletTransfer;

public class PreviewWalletTransferHandlerTests : HandlerTestBase
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IWalletRepository _walletRepository = Substitute.For<IWalletRepository>();
    private readonly IWalletTransferRepository _transferRepository = Substitute.For<IWalletTransferRepository>();
    private readonly WalletTransferOptions _options = new()
    {
        MinimumAmount = 10_000m,
        MaximumAmount = 1_000_000_000m,
        DailyLimit = 50_000_000m,
        OtpLength = 6,
        OtpTtlSeconds = 180,
        MaxPendingTransfersPerHour = 5,
        Currency = "IRT"
    };

    private readonly PreviewWalletTransferHandler _sut;

    public PreviewWalletTransferHandlerTests()
    {
        CurrentUserService.UserId.Returns((Guid?)Guid.NewGuid());

        _sut = new PreviewWalletTransferHandler(
            _userRepository,
            _walletRepository,
            _transferRepository,
            Options.Create(_options),
            CurrentUserService);
    }

    private static Users NewRecipient(string phone = "09121234567")
        => new UserBuilder().WithPhoneNumber(PhoneNumber.Create(phone)).Build();

    [Fact]
    public async Task Handle_WhenRecipientPhoneNumberIsInvalid_ReturnsFailureWithDomainMessage()
    {
        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("not-a-phone", 20_000m),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
        result.Error.Message.ShouldNotBeNullOrWhiteSpace();
        await _userRepository.DidNotReceiveWithAnyArgs()
            .GetByPhoneNumberAsync(default!, default);
    }

    [Fact]
    public async Task Handle_WhenRecipientNotFound_ReturnsNotFound()
    {
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns((Users?)null);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
    }

    [Fact]
    public async Task Handle_WhenRecipientIsSameAsSender_ReturnsFailure()
    {
        var recipient = NewRecipient();
        CurrentUserService.UserId.Returns((Guid?)recipient.Id.Value);

        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Failure);
        result.Error.Message.ShouldContain("خود");
    }

    [Fact]
    public async Task Handle_WhenRecipientIsInactive_ReturnsFailure()
    {
        var recipient = NewRecipient();
        recipient.Deactivate();

        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Failure);
        result.Error.Message.ShouldContain("غیرفعال");
    }

    [Fact]
    public async Task Handle_WhenRecipientWalletIsFrozen_ReturnsFailure()
    {
        var recipient = NewRecipient();
        var recipientWallet = new WalletBuilder().WithOwnerId(recipient.Id).Build();
        recipientWallet.Freeze("suspicious", UserId.NewId(), TestClock.UtcNow);

        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);

        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(null, recipientWallet);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Failure);
        result.Error.Message.ShouldContain("مسدود");
    }

    [Fact]
    public async Task Handle_WhenAmountExceedsSenderAvailableBalance_ReturnsPreviewWithWarningAndCannotProceed()
    {
        var recipient = NewRecipient();

        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);

        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(null, (Wallets?)null);

        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.CanProceed.ShouldBeFalse();
        result.Value.Warning.ShouldNotBeNull();
        result.Value.Warning!.ShouldContain("موجودی");
        result.Value.SenderAvailableBalance.ShouldBe(0m);
    }

    [Fact]
    public async Task Handle_WhenAmountExceedsRemainingDailyLimit_ReturnsPreviewWithDailyLimitWarning()
    {
        var recipient = NewRecipient();
        var senderId = CurrentUserService.UserId!.Value;
        var senderWallet = new WalletBuilder().WithOwnerId(UserId.From(senderId)).Build();

        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);

        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);

        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(_options.DailyLimit);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.CanProceed.ShouldBeFalse();
        result.Value.RemainingDailyLimit.ShouldBe(0m);
        result.Value.Warning.ShouldNotBeNull();
        result.Value.Warning!.ShouldContain("سقف روزانه");
    }

    [Fact]
    public async Task Handle_WhenAmountBelowMinimumAmount_ReturnsPreviewWithMinimumAmountWarning()
    {
        var recipient = NewRecipient();
        var senderId = CurrentUserService.UserId!.Value;
        var senderWallet = new WalletBuilder().WithOwnerId(UserId.From(senderId)).Build();

        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);

        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);

        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        var belowMin = _options.MinimumAmount - 1m;

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", belowMin),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.CanProceed.ShouldBeFalse();
        result.Value.Warning.ShouldNotBeNull();
        result.Value.Warning!.ShouldContain("حداقل");
    }

    [Fact]
    public async Task Handle_HappyPath_ReturnsPreviewWithCanProceedTrueAndNoWarning()
    {
        var recipient = NewRecipient();
        var senderId = CurrentUserService.UserId!.Value;

        var senderWallet = new WalletBuilder().WithOwnerId(UserId.From(senderId)).Build();

        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);

        _walletRepository
            .GetByUserIdAsync(
                Arg.Is<UserId>(x => x!.Value == senderId),
                Arg.Any<CancellationToken>())
            .Returns(senderWallet);
        _walletRepository
            .GetByUserIdAsync(
                Arg.Is<UserId>(x => x == recipient.Id),
                Arg.Any<CancellationToken>())
            .Returns((Wallets?)null);

        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        senderWallet.Credit(
            Money.Create(1_000_000m, "IRT"),
            "seed",
            "seed-ref-" + Guid.NewGuid().ToString("N"),
            TestClock.UtcNow,
            "idem-" + Guid.NewGuid().ToString("N"));

        var amount = 100_000m;

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", amount),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.CanProceed.ShouldBeTrue();
        result.Value.Warning.ShouldBeNull();
        result.Value.RecipientUserId.ShouldBe(recipient.Id.Value);
        result.Value.Amount.ShouldBe(amount);
        result.Value.DailyLimit.ShouldBe(_options.DailyLimit);
        result.Value.AlreadyTransferredToday.ShouldBe(0m);
        result.Value.RemainingDailyLimit.ShouldBe(_options.DailyLimit);
        result.Value.SenderAvailableBalance.ShouldBe(1_000_000m);
        result.Value.RecipientPhoneMasked.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Handle_UsesTodayInUtcAsDayForDailyLimitLookup()
    {
        var recipient = NewRecipient();
        var senderId = CurrentUserService.UserId!.Value;
        var senderWallet = new WalletBuilder().WithOwnerId(UserId.From(senderId)).Build();

        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);

        DateTime capturedDay = default;
        _transferRepository
            .SumCompletedAmountForDayAsync(
                Arg.Any<UserId>(),
                Arg.Do<DateTime>(d => capturedDay = d),
                Arg.Any<CancellationToken>())
            .Returns(0m);

        await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        capturedDay.ShouldBe(TestClock.UtcNow.Date);
    }

    [Fact]
    public async Task Handle_PassesSenderUserIdBuiltFromCurrentUserToTransferRepository()
    {
        var recipient = NewRecipient();
        var senderId = CurrentUserService.UserId!.Value;

        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(null, (Wallets?)null);

        UserId? capturedUserId = null;
        _transferRepository
            .SumCompletedAmountForDayAsync(
                Arg.Do<UserId>(u => capturedUserId = u),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(0m);

        await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        capturedUserId.ShouldNotBeNull();
        capturedUserId!.Value.ShouldBe(senderId);
    }

    private Wallets FundedSenderWallet(Guid senderId, decimal balance)
    {
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(senderId)).Build();
        wallet.Credit(
            Money.Create(balance, "IRT"),
            "seed",
            "seed-ref-" + Guid.NewGuid().ToString("N"),
            TestClock.UtcNow,
            "idem-" + Guid.NewGuid().ToString("N"));
        return wallet;
    }

    [Fact]
    public async Task Handle_WhenAmountEqualsMinimum_CanProceedWithNoWarning()
    {
        var recipient = NewRecipient();
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        var senderWallet = FundedSenderWallet(CurrentUserService.UserId!.Value, 1_000_000m);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);
        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", _options.MinimumAmount),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.CanProceed.ShouldBeTrue();
        result.Value.Warning.ShouldBeNull();
    }

    [Fact]
    public async Task Handle_WhenAmountEqualsSenderAvailable_CanProceedWithNoWarning()
    {
        var recipient = NewRecipient();
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        var senderWallet = FundedSenderWallet(CurrentUserService.UserId!.Value, 50_000m);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);
        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 50_000m),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.CanProceed.ShouldBeTrue();
        result.Value.Warning.ShouldBeNull();
        result.Value.SenderAvailableBalance.ShouldBe(50_000m);
    }

    [Fact]
    public async Task Handle_WhenAmountEqualsRemainingDailyLimit_CanProceedWithNoWarning()
    {
        var recipient = NewRecipient();
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        var senderWallet = FundedSenderWallet(CurrentUserService.UserId!.Value, 1_000_000m);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);
        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(_options.DailyLimit - 50_000m);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 50_000m),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.CanProceed.ShouldBeTrue();
        result.Value.Warning.ShouldBeNull();
        result.Value.RemainingDailyLimit.ShouldBe(50_000m);
    }

    [Fact]
    public async Task Handle_WhenAmountBelowMinimum_ReturnsExactMinimumWarning()
    {
        var recipient = NewRecipient();
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        var senderWallet = FundedSenderWallet(CurrentUserService.UserId!.Value, 1_000_000m);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);
        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", _options.MinimumAmount - 1m),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.CanProceed.ShouldBeFalse();
        result.Value.Warning.ShouldBe("حداقل مبلغ انتقال 10,000 تومان است.");
    }

    [Fact]
    public async Task Handle_WhenAmountExceedsRemaining_ReturnsExactDailyWarning()
    {
        var recipient = NewRecipient();
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        var senderWallet = FundedSenderWallet(CurrentUserService.UserId!.Value, 1_000_000m);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);
        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(_options.DailyLimit - 10_000m);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.CanProceed.ShouldBeFalse();
        result.Value.Warning.ShouldBe("مبلغ درخواستی از سقف روزانه انتقال بیشتر است.");
        result.Value.RemainingDailyLimit.ShouldBe(10_000m);
    }

    [Fact]
    public async Task Handle_WhenAmountExceedsBalance_ReturnsExactBalanceWarning()
    {
        var recipient = NewRecipient();
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        var senderWallet = FundedSenderWallet(CurrentUserService.UserId!.Value, 10_000m);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);
        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.CanProceed.ShouldBeFalse();
        result.Value.Warning.ShouldBe("موجودی قابل برداشت کافی نیست.");
    }

    [Fact]
    public async Task Handle_WhenSenderWalletMissing_TreatsAvailableBalanceAsZero()
    {
        var recipient = NewRecipient();
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns((Wallets?)null, (Wallets?)null);
        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.SenderAvailableBalance.ShouldBe(0m);
        result.Value.CanProceed.ShouldBeFalse();
        result.Value.Warning.ShouldBe("موجودی قابل برداشت کافی نیست.");
    }

    [Fact]
    public async Task Handle_WhenRecipientHasFullName_DisplayNameIsFullName()
    {
        var recipient = new UserBuilder()
            .WithPhoneNumber(PhoneNumber.Create("09121234567"))
            .WithFullName(FullName.Create("علی", "رضایی"))
            .Build();
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        var senderWallet = FundedSenderWallet(CurrentUserService.UserId!.Value, 1_000_000m);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);
        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.RecipientDisplayName.ShouldBe("علی رضایی");
        result.Value.RecipientPhoneMasked.ShouldBe("0912****567");
    }

    [Fact]
    public async Task Handle_WhenRecipientHasNoNameOrPhone_DisplayNameIsGenericAndMasksRequestPhone()
    {
        var recipient = new UserBuilder()
            .WithPhoneNumber(null)
            .WithFullName(FullName.Empty())
            .Build();
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
        var senderWallet = FundedSenderWallet(CurrentUserService.UserId!.Value, 1_000_000m);
        _walletRepository
            .GetByUserIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(senderWallet, (Wallets?)null);
        _transferRepository
            .SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        var result = await _sut.Handle(
            new PreviewWalletTransferQuery("09121234567", 20_000m),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.RecipientDisplayName.ShouldBe("کاربر");
        result.Value.RecipientPhoneMasked.ShouldBe("0912****567");
    }
}

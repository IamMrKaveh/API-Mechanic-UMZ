using Infrastructure.Persistence;
using Application.Auth.Contracts;
using Application.Wallet.Features.Commands.InitiateWalletTransfer;
using Application.Wallet.Features.Shared;
using Application.Wallet.Options;
using Domain.Security.Enums;
using Domain.Security.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Aggregates;
using Domain.Wallet.Interfaces;
using Microsoft.Extensions.Options;
using SharedKernel.Abstractions.Interfaces;
using Users = Domain.User.Aggregates.User;
using Wallets = Domain.Wallet.Aggregates.Wallet;

namespace Tests.Application.Wallet.Features.Commands.InitiateWalletTransfer;

public sealed class InitiateWalletTransferHandlerTests : HandlerTestBase
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IWalletRepository _walletRepository = Substitute.For<IWalletRepository>();
    private readonly IWalletTransferRepository _transferRepository = Substitute.For<IWalletTransferRepository>();
    private readonly IOtpService _otpService = Substitute.For<IOtpService>();
    private readonly IPostCommitActions _postCommitActions = new PostCommitActions();
    private readonly IOptions<WalletTransferOptions> _options = Options.Create(new WalletTransferOptions());

    private readonly InitiateWalletTransferHandler _sut;

    public InitiateWalletTransferHandlerTests()
    {

        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns("otp-hash");
        _otpService.SendOtpAsync(Arg.Any<PhoneNumber>(), Arg.Any<OtpCode>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<bool>.Success(true));

        _sut = new InitiateWalletTransferHandler(
            _userRepository, _walletRepository, _transferRepository, _postCommitActions, _otpService,
            DateTimeProvider, _options, CurrentUserService);
    }

    private Users BuildUser(PhoneNumber phone) =>
        new UserBuilder().WithPhoneNumber(phone).Build();

    [Fact]
    public async Task Handle_WhenSenderHasNoPhoneNumber_ReturnsFailure()
    {
        var senderId = UserId.NewId();
        CurrentUserService.UserId.Returns(senderId.Value);
        _userRepository.GetByIdAsync(senderId, Arg.Any<CancellationToken>())
            .Returns(new UserBuilder().WithPhoneNumber(null).Build());

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenSenderIsInactive_RejectsNewTransfer()
    {
        var senderId = UserId.NewId();
        CurrentUserService.UserId.Returns(senderId.Value);
        var sender = BuildUser(PhoneNumber.Create("09120000000"));
        sender.Deactivate();
        _userRepository.GetByIdAsync(senderId, Arg.Any<CancellationToken>()).Returns(sender);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe(WalletOwnerActivityPolicy.InactiveOwnerMessage);
        await _transferRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Handle_WhenRecipientNotFound_ReturnsNotFound()
    {
        var senderId = UserId.NewId();
        CurrentUserService.UserId.Returns(senderId.Value);
        _userRepository.GetByIdAsync(senderId, Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09120000000")));
        _userRepository.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns((Users?)null);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenRecipientIsSameAsSender_ReturnsFailure()
    {
        var senderPhone = PhoneNumber.Create("09120000000");
        var sender = new UserBuilder().WithPhoneNumber(senderPhone).Build();
        CurrentUserService.UserId.Returns(sender.Id.Value);
        _userRepository.GetByIdAsync(sender.Id, Arg.Any<CancellationToken>()).Returns(sender);
        _userRepository.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>()).Returns(sender);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand(senderPhone.Value, 50_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("انتقال به کیف پول خود مجاز نیست.");
    }

    [Fact]
    public async Task Handle_WhenSenderWalletNotFound_ReturnsNotFound()
    {
        var senderId = UserId.NewId();
        CurrentUserService.UserId.Returns(senderId.Value);
        _userRepository.GetByIdAsync(senderId, Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09120000000")));
        _userRepository.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09121111111")));
        _walletRepository.GetByUserIdAsync(senderId, Arg.Any<CancellationToken>())
            .Returns((Wallets?)null);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenAmountBelowMinimum_ReturnsFailure()
    {
        var senderId = UserId.NewId();
        CurrentUserService.UserId.Returns(senderId.Value);
        var sender = BuildUser(PhoneNumber.Create("09120000000"));
        _userRepository.GetByIdAsync(senderId, Arg.Any<CancellationToken>()).Returns(sender);
        _userRepository.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09121111111")));
        var wallet = new WalletBuilder().WithOwnerId(senderId).Build();
        wallet.Credit(Money.Create(1_000_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        _walletRepository.GetByUserIdAsync(senderId, Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 5_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenInsufficientBalance_ReturnsFailure()
    {
        var senderId = UserId.NewId();
        CurrentUserService.UserId.Returns(senderId.Value);
        _userRepository.GetByIdAsync(senderId, Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09120000000")));
        _userRepository.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09121111111")));
        var wallet = new WalletBuilder().WithOwnerId(senderId).Build();
        _walletRepository.GetByUserIdAsync(senderId, Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenValid_EnqueuesOtpSendWithoutSendingBeforeCommit()
    {
        var senderId = UserId.NewId();
        CurrentUserService.UserId.Returns(senderId.Value);
        _userRepository.GetByIdAsync(senderId, Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09120000000")));
        _userRepository.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09121111111")));
        var wallet = new WalletBuilder().WithOwnerId(senderId).Build();
        wallet.Credit(Money.Create(1_000_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        _walletRepository.GetByUserIdAsync(senderId, Arg.Any<CancellationToken>()).Returns(wallet);
        _transferRepository.SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);
        _transferRepository.CountRecentPendingByUserAsync(Arg.Any<UserId>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(0);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, "test transfer"), CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.TransferId.ShouldNotBe(Guid.Empty);
        result.Value.OtpLength.ShouldBe(new WalletTransferOptions().OtpLength);
        await _transferRepository.Received(1).AddAsync(Arg.Any<WalletTransfer>(), Arg.Any<CancellationToken>());
        _postCommitActions.Count.ShouldBe(1);
        await _otpService.DidNotReceiveWithAnyArgs().SendOtpAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_WhenOtpSendFails_KeepsTransferPendingAndSurfacesFailureOnlyAfterCommit()
    {
        var senderId = UserId.NewId();
        CurrentUserService.UserId.Returns(senderId.Value);
        _userRepository.GetByIdAsync(senderId, Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09120000000")));
        _userRepository.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09121111111")));
        var wallet = new WalletBuilder().WithOwnerId(senderId).Build();
        wallet.Credit(Money.Create(1_000_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        _walletRepository.GetByUserIdAsync(senderId, Arg.Any<CancellationToken>()).Returns(wallet);
        _transferRepository.SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(0m);
        _transferRepository.CountRecentPendingByUserAsync(Arg.Any<UserId>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(0);
        _otpService.SendOtpAsync(Arg.Any<PhoneNumber>(), Arg.Any<OtpCode>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<bool>.Failure("sms provider down"));

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.ShouldBeSuccess();
        _postCommitActions.Count.ShouldBe(1);

        var drained = await _postCommitActions.DrainAsync(0);

        drained.Count.ShouldBe(1);
        drained[0].IsFailure.ShouldBeTrue();
        drained[0].Error.Message.ShouldBe("sms provider down");
    }

    [Fact]
    public async Task Handle_WhenTooManyPendingTransfers_ReturnsConflict()
    {
        var senderId = UserId.NewId();
        CurrentUserService.UserId.Returns(senderId.Value);
        _userRepository.GetByIdAsync(senderId, Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09120000000")));
        _userRepository.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09121111111")));
        var wallet = new WalletBuilder().WithOwnerId(senderId).Build();
        wallet.Credit(Money.Create(1_000_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        _walletRepository.GetByUserIdAsync(senderId, Arg.Any<CancellationToken>()).Returns(wallet);
        _transferRepository.SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(0m);
        _transferRepository.CountRecentPendingByUserAsync(Arg.Any<UserId>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new WalletTransferOptions().MaxPendingTransfersPerHour);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
    }

    private void SetupSenderAndRecipient(Guid senderId, Users recipient)
    {
        CurrentUserService.UserId.Returns(senderId);
        _userRepository.GetByIdAsync(UserId.From(senderId), Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09120000000")));
        _userRepository.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(recipient);
    }

    private Wallets FundedWallet(Guid senderId, decimal balance)
    {
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(senderId)).Build();
        wallet.Credit(Money.Create(balance), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        _walletRepository.GetByUserIdAsync(UserId.From(senderId), Arg.Any<CancellationToken>()).Returns(wallet);
        return wallet;
    }

    [Fact]
    public async Task Handle_WhenSenderNotFound_ReturnsExactFailureWithoutRecipientLookup()
    {
        var senderId = Guid.NewGuid();
        CurrentUserService.UserId.Returns(senderId);
        _userRepository.GetByIdAsync(UserId.From(senderId), Arg.Any<CancellationToken>())
            .Returns((Users?)null);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("اطلاعات کاربر جهت ارسال کد تأیید کامل نیست.");
        await _userRepository.DidNotReceiveWithAnyArgs()
            .GetByPhoneNumberAsync(default!, default);
    }

    [Fact]
    public async Task Handle_WhenSenderPhoneMissing_ReturnsExactFailureBeforeRecipientLookup()
    {
        var senderId = UserId.NewId();
        CurrentUserService.UserId.Returns(senderId.Value);
        _userRepository.GetByIdAsync(senderId, Arg.Any<CancellationToken>())
            .Returns(new UserBuilder().WithPhoneNumber(null).Build());
        _userRepository.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(BuildUser(PhoneNumber.Create("09121111111")));

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("اطلاعات کاربر جهت ارسال کد تأیید کامل نیست.");
        await _userRepository.DidNotReceiveWithAnyArgs()
            .GetByPhoneNumberAsync(default!, default);
    }

    [Fact]
    public async Task Handle_WhenAmountEqualsMinimum_Succeeds()
    {
        var senderId = Guid.NewGuid();
        SetupSenderAndRecipient(senderId, BuildUser(PhoneNumber.Create("09121111111")));
        FundedWallet(senderId, 1_000_000m);
        _transferRepository.SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);
        _transferRepository.CountRecentPendingByUserAsync(Arg.Any<UserId>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(0);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", new WalletTransferOptions().MinimumAmount, null), CancellationToken.None);

        result.ShouldBeSuccess();
    }

    [Fact]
    public async Task Handle_WhenAmountBelowMinimum_ReturnsExactMessage()
    {
        var senderId = Guid.NewGuid();
        SetupSenderAndRecipient(senderId, BuildUser(PhoneNumber.Create("09121111111")));
        FundedWallet(senderId, 1_000_000m);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 5_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("حداقل مبلغ انتقال 10,000 تومان است.");
    }

    [Fact]
    public async Task Handle_WhenAmountEqualsMaximum_FailsDailyLimitNotMaximum()
    {
        var senderId = Guid.NewGuid();
        SetupSenderAndRecipient(senderId, BuildUser(PhoneNumber.Create("09121111111")));
        FundedWallet(senderId, 2_000_000_000m);
        _transferRepository.SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", new WalletTransferOptions().MaximumAmount, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("مجموع انتقال روزانه از سقف مجاز (50,000,000 تومان) عبور می‌کند.");
    }

    [Fact]
    public async Task Handle_WhenAmountAboveMaximum_ReturnsExactMessage()
    {
        var senderId = Guid.NewGuid();
        SetupSenderAndRecipient(senderId, BuildUser(PhoneNumber.Create("09121111111")));
        FundedWallet(senderId, 2_000_000_000m);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", new WalletTransferOptions().MaximumAmount + 1m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("حداکثر مبلغ انتقال 1,000,000,000 تومان است.");
    }

    [Fact]
    public async Task Handle_WhenDailyTotalWouldExceedLimit_ReturnsExactDailyMessage()
    {
        var senderId = Guid.NewGuid();
        SetupSenderAndRecipient(senderId, BuildUser(PhoneNumber.Create("09121111111")));
        FundedWallet(senderId, 100_000_000m);
        _transferRepository.SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(40_000_000m);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 20_000_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("مجموع انتقال روزانه از سقف مجاز (50,000,000 تومان) عبور می‌کند.");
    }

    [Fact]
    public async Task Handle_WhenDailyTotalExactlyEqualsLimit_Succeeds()
    {
        var senderId = Guid.NewGuid();
        SetupSenderAndRecipient(senderId, BuildUser(PhoneNumber.Create("09121111111")));
        FundedWallet(senderId, 100_000_000m);
        _transferRepository.SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(30_000_000m);
        _transferRepository.CountRecentPendingByUserAsync(Arg.Any<UserId>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(0);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 20_000_000m, null), CancellationToken.None);

        result.ShouldBeSuccess();
    }

    [Fact]
    public async Task Handle_WhenRecipientInactive_ReturnsExactFailure()
    {
        var senderId = Guid.NewGuid();
        var recipient = BuildUser(PhoneNumber.Create("09121111111"));
        recipient.Deactivate();
        SetupSenderAndRecipient(senderId, recipient);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("حساب کاربری گیرنده غیرفعال است.");
    }

    [Fact]
    public async Task Handle_WhenInsufficientBalance_ReturnsExactMessage()
    {
        var senderId = Guid.NewGuid();
        SetupSenderAndRecipient(senderId, BuildUser(PhoneNumber.Create("09121111111")));
        FundedWallet(senderId, 10_000m);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("موجودی قابل برداشت کافی نیست.");
    }

    [Fact]
    public async Task Handle_WhenValid_ReturnsExactResultDto()
    {
        var senderId = Guid.NewGuid();
        SetupSenderAndRecipient(senderId, BuildUser(PhoneNumber.Create("09121111111")));
        FundedWallet(senderId, 1_000_000m);
        _transferRepository.SumCompletedAmountForDayAsync(Arg.Any<UserId>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);
        _transferRepository.CountRecentPendingByUserAsync(Arg.Any<UserId>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(0);

        var result = await _sut.Handle(
            new InitiateWalletTransferCommand("09121111111", 50_000m, "test transfer"), CancellationToken.None);

        result.ShouldBeSuccess();
        var addCall = _transferRepository.ReceivedCalls()
            .Single(c => c.GetMethodInfo().Name == "AddAsync");
        var capturedTransfer = addCall.GetArguments()[0].ShouldBeOfType<WalletTransfer>();
        result.Value.TransferId.ShouldBe(capturedTransfer.Id.Value);
        result.Value.SenderPhoneMasked.ShouldBe("0912****000");
        result.Value.OtpExpiresAt.ShouldBe(capturedTransfer.OtpExpiresAt);
        result.Value.OtpTtlSeconds.ShouldBe(180);
        result.Value.OtpLength.ShouldBe(6);
    }
}

using Application.Auth.Contracts;
using Application.Common.Exceptions;
using Application.Wallet.Features.Commands.ConfirmWalletTransfer;
using SharedKernel.ValueObjects;
using Domain.Security.ValueObjects;
using Domain.User.Interfaces;
using UserAggregate = Domain.User.Aggregates.User;
using Domain.User.ValueObjects;
using Domain.Wallet.Aggregates;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using Domain.Wallet.ValueObjects;
using SharedKernel.Abstractions.Interfaces;
using Wallets = Domain.Wallet.Aggregates.Wallet;

namespace Tests.Application.Wallet.Features.Commands.ConfirmWalletTransfer;

public sealed class ConfirmWalletTransferHandlerTests : HandlerTestBase
{
    private readonly IWalletTransferRepository _transferRepository = Substitute.For<IWalletTransferRepository>();
    private readonly IWalletRepository _walletRepository = Substitute.For<IWalletRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IOtpService _otpService = Substitute.For<IOtpService>();
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>();

    private readonly ConfirmWalletTransferHandler _sut;

    public ConfirmWalletTransferHandlerTests()
    {

        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new FakeLockHandle("wallet", true));
        _sut = new ConfirmWalletTransferHandler(
            _transferRepository, _walletRepository, _userRepository, _otpService,
            UnitOfWork, AuditService, DateTimeProvider, CurrentUserService, _distributedLock);
    }

    [Fact]
    public async Task Handle_WhenTransferNotFound_ReturnsNotFound()
    {
        CurrentUserService.UserId.Returns(Guid.NewGuid());
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>())
            .Returns((WalletTransfer?)null);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(Guid.NewGuid(), "123456"), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenCallerIsNotSender_ReturnsForbidden()
    {
        var otherUser = UserId.NewId();
        CurrentUserService.UserId.Returns(otherUser.Value);
        var transfer = new WalletTransferBuilder().FromUser(UserId.NewId()).ToUser(UserId.NewId()).WithAmount(50_000m).Build();
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Forbidden);
    }

    [Fact]
    public async Task Handle_WhenLockNotAcquired_ReturnsConflict()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var transfer = new WalletTransferBuilder().FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).Build();
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns((ILockHandle?)null);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
    }

    [Fact]
    public async Task Handle_WhenOtpCodeInvalid_ReturnsFailure()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var transfer = new WalletTransferBuilder().FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).Build();
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "abcxyz"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenOtpMismatch_ReturnsFailure()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var correctHash = "expected-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).WithOtpHash(correctHash).Build();
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns("wrong-hash");

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        transfer.OtpAttempts.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_WhenValid_TransfersFundsAndReturnsSuccess()
    {
        var fromUser = UserId.NewId();
        var toUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var hash = "matching-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(toUser).WithAmount(50_000m).WithOtpHash(hash).Build();

        var senderWallet = new WalletBuilder().WithOwnerId(fromUser).Build();
        senderWallet.Credit(Money.Create(200_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        var recipientWallet = new WalletBuilder().WithOwnerId(toUser).Build();
        var recipient = new UserBuilder().WithPhoneNumber(PhoneNumber.Create("09121234567")).Build();

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns(hash);
        _walletRepository.GetByUserIdForUpdateAsync(fromUser, Arg.Any<CancellationToken>()).Returns(senderWallet);
        _walletRepository.GetByUserIdForUpdateAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipientWallet);
        _userRepository.GetByIdAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipient);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldBeSuccess();
        transfer.Status.ShouldBe(WalletTransferStatus.Completed);
        senderWallet.Balance.Amount.ShouldBe(150_000m);
        recipientWallet.Balance.Amount.ShouldBe(50_000m);
        await UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSenderWalletNotFound_MarksTransferFailedAndReturnsFailure()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var hash = "matching-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).WithOtpHash(hash).Build();

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns(hash);
        _walletRepository.GetByUserIdForUpdateAsync(fromUser, Arg.Any<CancellationToken>())
            .Returns((Wallets?)null);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        transfer.Status.ShouldBe(WalletTransferStatus.Failed);
    }

    [Fact]
    public async Task Handle_WhenTransferNotPendingOtp_ReturnsFailure()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var transfer = new WalletTransferBuilder().FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).Build();
        transfer.Cancel(fromUser, TestClock.UtcNow);

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenFromUserGuidIsGreater_LocksSmallerUserFirst()
    {
        var fromGuid = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var toGuid = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var fromUser = UserId.From(fromGuid);
        var toUser = UserId.From(toGuid);
        CurrentUserService.UserId.Returns(fromGuid);
        var hash = "matching-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(toUser).WithAmount(50_000m).WithOtpHash(hash).Build();
        var senderWallet = new WalletBuilder().WithOwnerId(fromUser).Build();
        senderWallet.Credit(Money.Create(200_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        var recipientWallet = new WalletBuilder().WithOwnerId(toUser).Build();
        var recipient = new UserBuilder().WithPhoneNumber(PhoneNumber.Create("09121234567")).Build();

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns(hash);
        _walletRepository.GetByUserIdForUpdateAsync(fromUser, Arg.Any<CancellationToken>()).Returns(senderWallet);
        _walletRepository.GetByUserIdForUpdateAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipientWallet);
        _userRepository.GetByIdAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipient);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldBeSuccess();
        var lockKeys = _distributedLock.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == "AcquireAsync")
            .Select(c => c.GetArguments()[0] as string)
            .ToArray();
        lockKeys.ShouldBe([$"wallet:user:{toGuid:N}", $"wallet:user:{fromGuid:N}"]);
    }

    [Fact]
    public async Task Handle_WhenSecondLockNotAcquired_ReturnsConflictForRecipientWallet()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var transfer = new WalletTransferBuilder().FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).Build();
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => new FakeLockHandle("wallet", true),
                _ => (ILockHandle?)null);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
        result.Error.Message.ShouldBe("عملیات دیگری روی کیف پول گیرنده در حال انجام است. لطفاً چند لحظه بعد تلاش کنید.");
    }

    [Fact]
    public async Task Handle_WhenRecipientWalletInactive_MarksTransferFailedAndReturnsExactFailure()
    {
        var fromUser = UserId.NewId();
        var toUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var hash = "matching-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(toUser).WithAmount(50_000m).WithOtpHash(hash).Build();
        var senderWallet = new WalletBuilder().WithOwnerId(fromUser).Build();
        senderWallet.Credit(Money.Create(200_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        var recipientWallet = new WalletBuilder().WithOwnerId(toUser).Build();
        recipientWallet.Freeze("fraud-check", UserId.NewId(), TestClock.UtcNow);

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns(hash);
        _walletRepository.GetByUserIdForUpdateAsync(fromUser, Arg.Any<CancellationToken>()).Returns(senderWallet);
        _walletRepository.GetByUserIdForUpdateAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipientWallet);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("کیف پول گیرنده در حال حاضر مسدود است.");
        transfer.Status.ShouldBe(WalletTransferStatus.Failed);
        senderWallet.Balance.Amount.ShouldBe(200_000m);
        recipientWallet.Balance.Amount.ShouldBe(0m);
    }

    [Fact]
    public async Task Handle_WhenSenderBalanceInsufficient_DoesNotCreditRecipient()
    {
        var fromUser = UserId.NewId();
        var toUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var hash = "matching-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(toUser).WithAmount(50_000m).WithOtpHash(hash).Build();

        Wallets senderWallet;
        Wallets recipientWallet;
        do
        {
            senderWallet = new WalletBuilder().WithOwnerId(fromUser).Build();
            recipientWallet = new WalletBuilder().WithOwnerId(toUser).Build();
        }
        while (senderWallet.Id.Value.CompareTo(recipientWallet.Id.Value) < 0);

        senderWallet.Credit(Money.Create(10_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns(hash);
        _walletRepository.GetByUserIdForUpdateAsync(fromUser, Arg.Any<CancellationToken>()).Returns(senderWallet);
        _walletRepository.GetByUserIdForUpdateAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipientWallet);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        transfer.Status.ShouldBe(WalletTransferStatus.Failed);
        senderWallet.Balance.Amount.ShouldBe(10_000m);
        recipientWallet.Balance.Amount.ShouldBe(0m);
    }

    [Fact]
    public async Task Handle_WhenValid_ReturnsExactDtoAndAuditsCompletion()
    {
        var fromUser = UserId.NewId();
        var toUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var hash = "matching-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(toUser).WithAmount(50_000m).WithOtpHash(hash).Build();
        var senderWallet = new WalletBuilder().WithOwnerId(fromUser).Build();
        senderWallet.Credit(Money.Create(200_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        var recipientWallet = new WalletBuilder().WithOwnerId(toUser).Build();
        var recipient = new UserBuilder().WithPhoneNumber(PhoneNumber.Create("09121234567")).Build();

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns(hash);
        _walletRepository.GetByUserIdForUpdateAsync(fromUser, Arg.Any<CancellationToken>()).Returns(senderWallet);
        _walletRepository.GetByUserIdForUpdateAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipientWallet);
        _userRepository.GetByIdAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipient);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.TransferId.ShouldBe(transfer.Id.Value);
        result.Value.Status.ShouldBe("Completed");
        result.Value.Amount.ShouldBe(50_000m);
        result.Value.CorrelationId.ShouldBe(transfer.CorrelationId);
        result.Value.CompletedAt.ShouldBe(transfer.CompletedAt!.Value);
        result.Value.RecipientDisplayName.ShouldBe(recipient.FullName!.ToString());
        await AuditService.Received(1).LogSecurityEventAsync(
            "WalletTransferCompleted",
            Arg.Is<string>(s => s != null && s.Contains("50,000")),
            IpAddress.Unknown,
            fromUser,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenOtpCodeMalformed_ReturnsExactFailureMessage()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var transfer = new WalletTransferBuilder().FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).Build();
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "abcxyz"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("کد تأیید نامعتبر است.");
    }

    [Fact]
    public async Task Handle_WhenTransferCancelled_ReturnsFailureNamingStatus()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var transfer = new WalletTransferBuilder().FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).Build();
        transfer.Cancel(fromUser, TestClock.UtcNow);
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("درخواست انتقال در وضعیت 'Cancelled' قابل تأیید نیست.");
    }

    [Fact]
    public async Task Handle_WhenRepositoryThrowsConcurrency_ReturnsConflictAndAudits()
    {
        var fromUser = UserId.NewId();
        var toUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var hash = "matching-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(toUser).WithAmount(50_000m).WithOtpHash(hash).Build();
        var senderWallet = new WalletBuilder().WithOwnerId(fromUser).Build();
        senderWallet.Credit(Money.Create(200_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        var recipientWallet = new WalletBuilder().WithOwnerId(toUser).Build();

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns(hash);
        _walletRepository.GetByUserIdForUpdateAsync(fromUser, Arg.Any<CancellationToken>()).Returns(senderWallet);
        _walletRepository.GetByUserIdForUpdateAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipientWallet);
        _userRepository.GetByIdAsync(toUser, Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);
        _transferRepository.When(r => r.Update(Arg.Any<WalletTransfer>())).Do(_ => throw new ConcurrencyException());

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
        await AuditService.Received(1).LogSystemEventAsync(
            "WalletTransferConcurrencyConflict",
            Arg.Is<string>(s => s != null && s.Contains(transfer.Id.Value.ToString())),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenFromUserGuidIsSmaller_LocksSenderFirst()
    {
        var fromGuid = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var toGuid = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var fromUser = UserId.From(fromGuid);
        var toUser = UserId.From(toGuid);
        CurrentUserService.UserId.Returns(fromGuid);
        var hash = "matching-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(toUser).WithAmount(50_000m).WithOtpHash(hash).Build();
        var senderWallet = new WalletBuilder().WithOwnerId(fromUser).Build();
        senderWallet.Credit(Money.Create(200_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        var recipientWallet = new WalletBuilder().WithOwnerId(toUser).Build();
        var recipient = new UserBuilder().WithPhoneNumber(PhoneNumber.Create("09121234567")).Build();

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns(hash);
        _walletRepository.GetByUserIdForUpdateAsync(fromUser, Arg.Any<CancellationToken>()).Returns(senderWallet);
        _walletRepository.GetByUserIdForUpdateAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipientWallet);
        _userRepository.GetByIdAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipient);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldBeSuccess();
        var lockKeys = _distributedLock.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == "AcquireAsync")
            .Select(c => c.GetArguments()[0] as string)
            .ToArray();
        lockKeys.ShouldBe([$"wallet:user:{fromGuid:N}", $"wallet:user:{toGuid:N}"]);
    }

    [Fact]
    public async Task Handle_WhenTransferNotFound_ReturnsExactNotFoundMessage()
    {
        CurrentUserService.UserId.Returns(Guid.NewGuid());
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>())
            .Returns((WalletTransfer?)null);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(Guid.NewGuid(), "123456"), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
        result.Error.Message.ShouldBe("درخواست انتقال یافت نشد.");
    }

    [Fact]
    public async Task Handle_WhenCallerIsNotSender_ReturnsExactForbiddenMessage()
    {
        CurrentUserService.UserId.Returns(UserId.NewId().Value);
        var transfer = new WalletTransferBuilder().FromUser(UserId.NewId()).ToUser(UserId.NewId()).WithAmount(50_000m).Build();
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Forbidden);
        result.Error.Message.ShouldBe("دسترسی به این درخواست انتقال مجاز نیست.");
    }

    [Fact]
    public async Task Handle_WhenFirstLockNotAcquired_ReturnsExactConflictMessage()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var transfer = new WalletTransferBuilder().FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).Build();
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns((ILockHandle?)null);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
        result.Error.Message.ShouldBe("عملیات دیگری روی این کیف پول در حال انجام است. لطفاً چند لحظه بعد تلاش کنید.");
    }

    [Fact]
    public async Task Handle_WhenOtpMismatch_PersistsAttemptViaUpdateAndSave()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).WithOtpHash("expected-hash").Build();
        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns("wrong-hash");

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        _transferRepository.Received(1).Update(transfer);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenValid_UpdatesBothWalletsAndTransfer()
    {
        var fromUser = UserId.NewId();
        var toUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var hash = "matching-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(toUser).WithAmount(50_000m).WithOtpHash(hash).Build();
        var senderWallet = new WalletBuilder().WithOwnerId(fromUser).Build();
        senderWallet.Credit(Money.Create(200_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        var recipientWallet = new WalletBuilder().WithOwnerId(toUser).Build();

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns(hash);
        _walletRepository.GetByUserIdForUpdateAsync(fromUser, Arg.Any<CancellationToken>()).Returns(senderWallet);
        _walletRepository.GetByUserIdForUpdateAsync(toUser, Arg.Any<CancellationToken>()).Returns(recipientWallet);
        _userRepository.GetByIdAsync(toUser, Arg.Any<CancellationToken>()).Returns((UserAggregate?)null);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldBeSuccess();
        _walletRepository.Received(1).Update(senderWallet);
        _walletRepository.Received(1).Update(recipientWallet);
        _transferRepository.Received(1).Update(transfer);
        result.Value.RecipientDisplayName.ShouldBe("کاربر");
    }

    [Fact]
    public async Task Handle_WhenSenderWalletNotFound_ReturnsExactNotFoundMessage()
    {
        var fromUser = UserId.NewId();
        CurrentUserService.UserId.Returns(fromUser.Value);
        var hash = "matching-hash";
        var transfer = new WalletTransferBuilder()
            .FromUser(fromUser).ToUser(UserId.NewId()).WithAmount(50_000m).WithOtpHash(hash).Build();

        _transferRepository.GetByIdAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _transferRepository.GetByIdForUpdateAsync(Arg.Any<WalletTransferId>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _otpService.HashOtp(Arg.Any<OtpCode>()).Returns(hash);
        _walletRepository.GetByUserIdForUpdateAsync(fromUser, Arg.Any<CancellationToken>())
            .Returns((Wallets?)null);

        var result = await _sut.Handle(new ConfirmWalletTransferCommand(transfer.Id.Value, "123456"), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
        result.Error.Message.ShouldBe("کیف پول فرستنده یافت نشد.");
        _transferRepository.Received(1).Update(transfer);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}

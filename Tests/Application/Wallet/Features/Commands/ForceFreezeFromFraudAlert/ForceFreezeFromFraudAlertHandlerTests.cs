using Application.Wallet.Features.Commands.ForceFreezeFromFraudAlert;
using Domain.User.ValueObjects;
using Domain.Wallet.Aggregates;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using Domain.Wallet.ValueObjects;
using SharedKernel.Abstractions.Interfaces;
using Wallets = Domain.Wallet.Aggregates.Wallet;

namespace Tests.Application.Wallet.Features.Commands.ForceFreezeFromFraudAlert;

public sealed class ForceFreezeFromFraudAlertHandlerTests : HandlerTestBase
{
    private readonly IWalletFraudAlertRepository _alertRepository = Substitute.For<IWalletFraudAlertRepository>();
    private readonly IWalletRepository _walletRepository = Substitute.For<IWalletRepository>();
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>();
    private readonly ForceFreezeFromFraudAlertHandler _sut;

    public ForceFreezeFromFraudAlertHandlerTests()
    {
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new FakeLockHandle("wallet", true));

        _sut = new ForceFreezeFromFraudAlertHandler(
            _alertRepository, _walletRepository, _distributedLock, AuditService, DateTimeProvider, CurrentUserService);
    }

    [Fact]
    public async Task Handle_WhenAlertNotFound_ReturnsNotFound()
    {
        CurrentUserService.UserId.Returns(Guid.NewGuid());
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>())
            .Returns((WalletFraudAlert?)null);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(Guid.NewGuid(), null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenAlertNotOpen_ReturnsConflict()
    {
        var adminId = UserId.NewId();
        CurrentUserService.UserId.Returns(adminId.Value);
        var alert = new WalletFraudAlertBuilder().Build();
        alert.Dismiss(adminId, "test", TestClock.UtcNow);
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>()).Returns(alert);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(alert.Id.Value, null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
    }

    [Fact]
    public async Task Handle_WhenLockNotAcquired_ReturnsConflict()
    {
        var adminId = UserId.NewId();
        CurrentUserService.UserId.Returns(adminId.Value);
        var alert = new WalletFraudAlertBuilder().Build();
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>()).Returns(alert);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns((ILockHandle?)null);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(alert.Id.Value, null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
    }

    [Fact]
    public async Task Handle_WhenWalletNotFound_ReturnsNotFound()
    {
        var adminId = UserId.NewId();
        CurrentUserService.UserId.Returns(adminId.Value);
        var alert = new WalletFraudAlertBuilder().Build();
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>()).Returns(alert);
        _walletRepository.GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns((Wallets?)null);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(alert.Id.Value, null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenValidAndWalletActive_FreezesWalletAndMarksReviewed()
    {
        var adminId = UserId.NewId();
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(adminId.Value);
        var alert = new WalletFraudAlertBuilder().WithUserId(ownerId).WithRuleName("HighVelocity").Build();
        var wallet = new WalletBuilder().WithOwnerId(ownerId).Build();
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>()).Returns(alert);
        _walletRepository.GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(alert.Id.Value, "check needed"), CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.IsActive.ShouldBeFalse();
        wallet.FrozenBy.ShouldBe(adminId);
        alert.Status.ShouldBe(FraudAlertStatus.Reviewed);
        _walletRepository.Received(1).Update(wallet);
        _alertRepository.Received(1).Update(alert);
        await AuditService.Received(1).LogSystemEventAsync(
            "WalletForceFrozenFromFraudAlert", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenWalletAlreadyInactive_DoesNotFreezeButMarksReviewed()
    {
        var adminId = UserId.NewId();
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(adminId.Value);
        var alert = new WalletFraudAlertBuilder().WithUserId(ownerId).Build();
        var wallet = new WalletBuilder().WithOwnerId(ownerId).Build();
        wallet.Freeze("prior freeze", UserId.NewId(), TestClock.UtcNow);

        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>()).Returns(alert);
        _walletRepository.GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(alert.Id.Value, null), CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.IsActive.ShouldBeFalse();
        alert.Status.ShouldBe(FraudAlertStatus.Reviewed);
    }

    [Fact]
    public async Task Handle_WhenValidWithNote_FreezesWithExactReasonReviewNoteAndAudit()
    {
        var adminId = UserId.NewId();
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(adminId.Value);
        var alert = new WalletFraudAlertBuilder()
            .WithUserId(ownerId)
            .WithRuleName("HighVelocity")
            .WithDescription("velocity spike")
            .Build();
        var wallet = new WalletBuilder().WithOwnerId(ownerId).Build();
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>()).Returns(alert);
        _walletRepository.GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(alert.Id.Value, "check needed"), CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.FreezeReason.ShouldBe($"[Force-Freeze from Alert {alert.Id.Value:N}] HighVelocity: velocity spike | Note: check needed");
        alert.ReviewNote.ShouldBe("[FORCE-FREEZE-APPLIED] check needed");
        await AuditService.Received(1).LogSystemEventAsync(
            "WalletForceFrozenFromFraudAlert",
            $"کیف پول کاربر {ownerId.Value} به‌واسطه‌ی هشدار {alert.Id.Value} توسط ادمین {adminId.Value} به‌صورت اجباری فریز و هشدار به‌عنوان بررسی‌شده ثبت شد. قانون: HighVelocity.",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenValidWithoutNote_FreezesWithExactReasonAndReviewNote()
    {
        var adminId = UserId.NewId();
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(adminId.Value);
        var alert = new WalletFraudAlertBuilder()
            .WithUserId(ownerId)
            .WithRuleName("HighVelocity")
            .WithDescription("velocity spike")
            .Build();
        var wallet = new WalletBuilder().WithOwnerId(ownerId).Build();
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>()).Returns(alert);
        _walletRepository.GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(alert.Id.Value, "   "), CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.FreezeReason.ShouldBe($"[Force-Freeze from Alert {alert.Id.Value:N}] HighVelocity: velocity spike");
        alert.ReviewNote.ShouldBe("[FORCE-FREEZE-APPLIED]");
    }

    [Fact]
    public async Task Handle_WhenAlertNotOpen_ReturnsExactConflictMessage()
    {
        var adminId = UserId.NewId();
        CurrentUserService.UserId.Returns(adminId.Value);
        var alert = new WalletFraudAlertBuilder().Build();
        alert.Dismiss(adminId, "test", TestClock.UtcNow);
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>()).Returns(alert);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(alert.Id.Value, null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
        result.Error.Message.ShouldBe($"این هشدار در وضعیت '{FraudAlertStatus.Dismissed}' است و امکان اعمال Force-Freeze وجود ندارد.");
    }

    [Fact]
    public async Task Handle_WhenLockNotAcquired_ReturnsExactConflictMessage()
    {
        var adminId = UserId.NewId();
        CurrentUserService.UserId.Returns(adminId.Value);
        var alert = new WalletFraudAlertBuilder().Build();
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>()).Returns(alert);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns((ILockHandle?)null);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(alert.Id.Value, null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
        result.Error.Message.ShouldBe("عملیات دیگری روی کیف پول در حال انجام است. لطفاً مجدداً تلاش کنید.");
    }

    [Fact]
    public async Task Handle_WhenAlertNotFound_ReturnsExactNotFoundMessage()
    {
        CurrentUserService.UserId.Returns(Guid.NewGuid());
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>())
            .Returns((WalletFraudAlert?)null);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(Guid.NewGuid(), null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
        result.Error.Message.ShouldBe("هشدار مورد نظر یافت نشد.");
    }

    [Fact]
    public async Task Handle_WhenWalletNotFound_ReturnsExactNotFoundMessage()
    {
        var adminId = UserId.NewId();
        CurrentUserService.UserId.Returns(adminId.Value);
        var alert = new WalletFraudAlertBuilder().Build();
        _alertRepository.GetByIdAsync(Arg.Any<WalletFraudAlertId>(), Arg.Any<CancellationToken>()).Returns(alert);
        _walletRepository.GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns((Wallets?)null);

        var result = await _sut.Handle(new ForceFreezeFromFraudAlertCommand(alert.Id.Value, null), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
        result.Error.Message.ShouldBe("کیف پول کاربر یافت نشد.");
    }
}

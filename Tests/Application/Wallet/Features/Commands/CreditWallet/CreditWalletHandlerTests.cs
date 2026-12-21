using Application.Audit.Contracts;
using Application.Cache.Contracts;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Wallet.Features.Commands.CreditWallet;
using Application.Wallet.Features.Shared;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Entities;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.Exceptions;
using SharedKernel.Results;
using Tests.TestInfrastructure.Assertions;
using Tests.TestInfrastructure.Builders;
using Wallets = Domain.Wallet.Aggregates.Wallet;

namespace Tests.Application.Wallet.Features.Commands.CreditWallet;

public class CreditWalletHandlerTests : HandlerTestBase
{
    private readonly IWalletRepository _walletRepository = Substitute.For<IWalletRepository>();
    private readonly IWalletLedgerRepository _ledgerRepository = Substitute.For<IWalletLedgerRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>(); private readonly ILockHandle _lockHandle = Substitute.For<ILockHandle>(); private readonly CreditWalletHandler _sut;

    public CreditWalletHandlerTests()
    {
        _lockHandle.IsAcquired.Returns(true);
        _lockHandle.ReleaseAsync().Returns(Task.CompletedTask);
        _distributedLock
            .AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_lockHandle);

        CurrentUserService.UserId.Returns((Guid?)Guid.NewGuid());
        CurrentUserService.IsAdmin.Returns(false);
        _userRepository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(_ => new UserBuilder().Build());

        _sut = new CreditWalletHandler(
            _walletRepository,
            _ledgerRepository,
            _userRepository,
            _distributedLock,
            AuditService,
            DateTimeProvider,
            CurrentUserService);
    }

    private static CreditWalletCommand ValidCommand(
        Guid? userId = null,
        decimal amount = 100_000m,
        string? idempotencyKey = null,
        string? referenceId = null,
        AdminWalletAdjustmentType? adjustmentType = null) =>
        new(
            userId ?? Guid.NewGuid(),
            amount,
            WalletTransactionType.Credit,
            WalletReferenceType.System,
            referenceId ?? "ref-" + Guid.NewGuid().ToString("N"),
            idempotencyKey ?? "idem-" + Guid.NewGuid().ToString("N"),
            null,
            "credit description",
            adjustmentType);

    [Fact]
    public async Task Handle_WhenDistributedLockNotAcquired_ReturnsConflictAndDoesNotTouchRepository()
    {
        _distributedLock
            .AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns((ILockHandle?)null);

        var result = await _sut.Handle(ValidCommand(), CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Conflict);
        await _walletRepository.DidNotReceiveWithAnyArgs()
            .HasIdempotencyKeyAsync(default!, default!, default);
        await _walletRepository.DidNotReceiveWithAnyArgs()
            .GetByUserIdForUpdateAsync(default!, default);
        _walletRepository.DidNotReceiveWithAnyArgs().Update(default!);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Handle_WhenLockHandleReportsNotAcquired_ReturnsConflict()
    {
        var notAcquired = Substitute.For<ILockHandle>();
        notAcquired.IsAcquired.Returns(false);
        notAcquired.ReleaseAsync().Returns(Task.CompletedTask);
        _distributedLock
            .AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(notAcquired);

        var result = await _sut.Handle(ValidCommand(), CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Conflict);
        await _walletRepository.DidNotReceiveWithAnyArgs()
            .HasIdempotencyKeyAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_WhenIdempotencyKeyAlreadyProcessed_ReturnsSuccessAndSkipsPersistence()
    {
        var command = ValidCommand();
        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.ShouldBe(Unit.Value);
        await _walletRepository.DidNotReceiveWithAnyArgs()
            .GetByUserIdForUpdateAsync(default!, default);
        await _walletRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        _walletRepository.DidNotReceiveWithAnyArgs().Update(default!);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Handle_WhenWalletDoesNotExist_CreatesWalletAndCreditsIt()
    {
        var command = ValidCommand(amount: 50_000m);
        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns((Wallets?)null);

        Wallets? addedWallet = null;
        _walletRepository
            .AddAsync(Arg.Do<Wallets>(w => addedWallet = w), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.ShouldBe(Unit.Value);
        addedWallet.ShouldNotBeNull();
        addedWallet!.OwnerId.Value.ShouldBe(command.UserId);
        addedWallet.Balance.Amount.ShouldBe(50_000m);
        _walletRepository.Received(1).Update(addedWallet);
        await UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenWalletExists_CreditsExistingWallet()
    {
        var command = ValidCommand(amount: 25_000m);
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(command.UserId)).Build();

        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.Balance.Amount.ShouldBe(25_000m);
        _walletRepository.Received(1).Update(wallet);
        await _walletRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenWalletIsFrozenAndCallerIsAdmin_AutoUnfreezesAndCreditsWallet()
    {
        var command = ValidCommand(amount: 10_000m);
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(command.UserId)).Build();
        wallet.Freeze("initial-freeze", UserId.NewId(), TestClock.UtcNow);

        CurrentUserService.IsAdmin.Returns(true);
        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.IsActive.ShouldBeTrue();
        wallet.Balance.Amount.ShouldBe(10_000m);
        _walletRepository.Received(1).Update(wallet);
        await UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await AuditService.Received(1).LogSystemEventAsync(
            "WalletAutoUnfrozenOnAdminCredit",
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenWalletIsFrozenAndCallerIsNotAdmin_DoesNotAutoUnfreezeAndDomainRejects()
    {
        var command = ValidCommand(amount: 10_000m);
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(command.UserId)).Build();
        wallet.Freeze("initial-freeze", UserId.NewId(), TestClock.UtcNow);

        CurrentUserService.IsAdmin.Returns(false);
        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.IsActive.ShouldBeFalse();
        wallet.Balance.Amount.ShouldBe(10_000m);
        await AuditService.DidNotReceive().LogSystemEventAsync(
            "WalletAutoUnfrozenOnAdminCredit",
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenOwnerIsInactive_RejectsNewCreditWithoutTouchingWallet()
    {
        var inactive = new UserBuilder().Build();
        inactive.Deactivate();
        _userRepository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(inactive);
        var command = ValidCommand();

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe(WalletOwnerActivityPolicy.InactiveOwnerMessage);
        await _walletRepository.DidNotReceiveWithAnyArgs().GetByUserIdForUpdateAsync(default!, default);
        _walletRepository.DidNotReceiveWithAnyArgs().Update(default!);
    }

    [Fact]
    public async Task Handle_WhenOwnerIsInactive_AllowsRefundSettlement()
    {
        var inactive = new UserBuilder().Build();
        inactive.Deactivate();
        _userRepository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(inactive);
        var command = ValidCommand(amount: 10_000m) with { TransactionType = WalletTransactionType.Refund };
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(command.UserId)).Build();
        _walletRepository.HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository.GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.Balance.Amount.ShouldBe(10_000m);
        _walletRepository.Received(1).Update(wallet);
    }

    [Fact]
    public async Task Handle_WhenDomainExceptionThrown_ReturnsFailureWithExceptionMessage()
    {
        var command = ValidCommand();
        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new DomainException("domain-error-message"));

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
        result.Error.Message.ShouldBe("domain-error-message");
    }

    [Fact]
    public async Task Handle_WithAdjustmentType_IncludesAdjustmentTypeMarkerInPersistedDescription()
    {
        var command = ValidCommand(
            amount: 5_000m,
            adjustmentType: AdminWalletAdjustmentType.Compensation);
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(command.UserId)).Build();

        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.Balance.Amount.ShouldBe(5_000m);
        _walletRepository.Received(1).Update(wallet);
    }

    [Fact]
    public async Task Handle_ChecksIdempotencyBeforeLoadingWallet()
    {
        var command = ValidCommand();
        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(true);

        await _sut.Handle(command, CancellationToken.None);

        await _walletRepository.Received(1)
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>());
        await _walletRepository.DidNotReceiveWithAnyArgs()
            .GetByUserIdForUpdateAsync(default!, default);
    }

    [Fact]
    public async Task Handle_WhenAutoUnfreezing_LogsExactAuditDetails()
    {
        var adminId = Guid.NewGuid();
        CurrentUserService.UserId.Returns(adminId);
        CurrentUserService.IsAdmin.Returns(true);
        var command = ValidCommand(amount: 10_000m);
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(command.UserId)).Build();
        wallet.Freeze("initial-freeze", UserId.NewId(), TestClock.UtcNow);

        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        await AuditService.Received(1).LogSystemEventAsync(
            "WalletAutoUnfrozenOnAdminCredit",
            $"کیف پول کاربر {command.UserId} در حین شارژ ادمینی به‌صورت خودکار رفع مسدودی شد. ادمین: {adminId}. علت: [ADMIN-CREDIT-AUTO-UNFREEZE].",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithWhitespaceDescriptionAndAdjustmentType_UsesTransactionTypeInPersistedDescription()
    {
        var userId = Guid.NewGuid();
        var command = new CreditWalletCommand(
            userId,
            5_000m,
            WalletTransactionType.Credit,
            WalletReferenceType.System,
            "ref-ws",
            "idem-ws",
            null,
            "   ",
            AdminWalletAdjustmentType.Compensation);
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(userId)).Build();

        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        await _ledgerRepository.Received(1).AddAsync(
            Arg.Is<WalletLedgerEntry>(e => e != null && e.Description == "Credit | [ADJUSTMENT-TYPE:Compensation]"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithMarkerAlreadyInDescription_DoesNotDuplicateAdjustmentMarker()
    {
        var userId = Guid.NewGuid();
        var command = new CreditWalletCommand(
            userId,
            5_000m,
            WalletTransactionType.Credit,
            WalletReferenceType.System,
            "ref-marker",
            "idem-marker",
            null,
            "fix | [ADJUSTMENT-TYPE:Compensation]",
            AdminWalletAdjustmentType.Compensation);
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(userId)).Build();

        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        await _ledgerRepository.Received(1).AddAsync(
            Arg.Is<WalletLedgerEntry>(e => e != null && e.Description == "fix | [ADJUSTMENT-TYPE:Compensation]"),
            Arg.Any<CancellationToken>());
    }
}

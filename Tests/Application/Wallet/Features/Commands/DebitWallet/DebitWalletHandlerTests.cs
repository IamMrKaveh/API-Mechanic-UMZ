using Application.Audit.Contracts;
using Application.Cache.Contracts;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Wallet.Features.Commands.DebitWallet;
using Application.Wallet.Features.Shared;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.Results;
using SharedKernel.ValueObjects;
using Tests.TestInfrastructure.Assertions;
using Tests.TestInfrastructure.Builders;
using Wallets = Domain.Wallet.Aggregates.Wallet;

namespace Tests.Application.Wallet.Features.Commands.DebitWallet;

public class DebitWalletHandlerTests : HandlerTestBase
{
    private readonly IWalletRepository _walletRepository = Substitute.For<IWalletRepository>();
    private readonly IWalletLedgerRepository _ledgerRepository = Substitute.For<IWalletLedgerRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>(); private readonly ILockHandle _lockHandle = Substitute.For<ILockHandle>(); private readonly DebitWalletHandler _sut;

    public DebitWalletHandlerTests()
    {
        _lockHandle.IsAcquired.Returns(true);
        _lockHandle.ReleaseAsync().Returns(Task.CompletedTask);
        _distributedLock
            .AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_lockHandle);

        CurrentUserService.UserId.Returns((Guid?)Guid.NewGuid());
        _userRepository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(_ => new UserBuilder().Build());

        _sut = new DebitWalletHandler(
            _walletRepository,
            _ledgerRepository,
            _userRepository,
            AuditService,
            CurrentUserService,
            DateTimeProvider,
            _distributedLock);
    }

    private static DebitWalletCommand ValidCommand(
        Guid? userId = null,
        decimal amount = 10_000m,
        string? idempotencyKey = null,
        string? referenceId = null) =>
        new(
            userId ?? Guid.NewGuid(),
            amount,
            WalletTransactionType.Debit,
            WalletReferenceType.System,
            idempotencyKey ?? "idem-" + Guid.NewGuid().ToString("N"),
            null,
            "debit description",
            referenceId);

    private static Wallets FundedWallet(Guid ownerId, decimal balance)
    {
        var wallet = new WalletBuilder().WithOwnerId(UserId.From(ownerId)).Build();
        if (balance > 0)
            wallet.Credit(Money.Create(balance), "initial-fund", "seed-ref", TestClock.UtcNow);
        return wallet;
    }

    [Fact]
    public async Task Handle_WhenDistributedLockNotAcquired_ReturnsConflict()
    {
        _distributedLock
            .AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns((ILockHandle?)null);

        var result = await _sut.Handle(ValidCommand(), CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Conflict);
        await _walletRepository.DidNotReceiveWithAnyArgs()
            .GetByUserIdForUpdateAsync(default!, default);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Handle_WhenIdempotencyKeyAlreadyProcessed_ReturnsSuccessWithoutLoadingWallet()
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
        _walletRepository.DidNotReceiveWithAnyArgs().Update(default!);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Handle_WhenWalletNotFound_ReturnsNotFound()
    {
        var command = ValidCommand();
        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns((Wallets?)null);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
        _walletRepository.DidNotReceiveWithAnyArgs().Update(default!);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Handle_WithInsufficientBalance_ReturnsFailureAndDoesNotSaveChanges()
    {
        var command = ValidCommand(amount: 500_000m);
        var wallet = FundedWallet(command.UserId, balance: 100_000m);

        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        wallet.Balance.Amount.ShouldBe(100_000m);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Handle_WithSufficientBalance_DebitsWallet()
    {
        var command = ValidCommand(amount: 30_000m, referenceId: "external-ref");
        var wallet = FundedWallet(command.UserId, balance: 100_000m);

        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.Balance.Amount.ShouldBe(70_000m);
        _walletRepository.Received(1).Update(wallet);
        await UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenWalletIsInactive_ReturnsFailureFromDomainException()
    {
        var command = ValidCommand(amount: 10_000m);
        var wallet = FundedWallet(command.UserId, balance: 100_000m);
        wallet.Freeze("compliance-hold", UserId.NewId(), TestClock.UtcNow);

        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        wallet.Balance.Amount.ShouldBe(100_000m);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Handle_WithoutExplicitReferenceId_UsesCurrentUserIdAsReferenceAndSucceeds()
    {
        var callerId = Guid.NewGuid();
        CurrentUserService.UserId.Returns((Guid?)callerId);
        var command = ValidCommand(amount: 5_000m, referenceId: null);
        var wallet = FundedWallet(command.UserId, balance: 100_000m);

        _walletRepository
            .HasIdempotencyKeyAsync(Arg.Any<UserId>(), command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(false);
        _walletRepository
            .GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(wallet);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.Balance.Amount.ShouldBe(95_000m);
        _walletRepository.Received(1).Update(wallet);
        await UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenOwnerIsInactive_RejectsDebitWithoutTouchingWallet()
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
}

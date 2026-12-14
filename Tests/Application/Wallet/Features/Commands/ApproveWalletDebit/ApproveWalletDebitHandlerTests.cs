using Application.Wallet.Features.Commands.ApproveWalletDebit;
using Application.Wallet.Features.Shared;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Entities;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using Domain.Wallet.ValueObjects;
using SharedKernel.Abstractions.Interfaces;
using Wallets = Domain.Wallet.Aggregates.Wallet;

namespace Tests.Application.Wallet.Features.Commands.ApproveWalletDebit;

public sealed class ApproveWalletDebitHandlerTests : HandlerTestBase
{
    private readonly IWalletDebitRequestRepository _debitRequestRepository = Substitute.For<IWalletDebitRequestRepository>();
    private readonly IWalletRepository _walletRepository = Substitute.For<IWalletRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>();
    private readonly ApproveWalletDebitHandler _sut;

    public ApproveWalletDebitHandlerTests()
    {
        _userRepository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(_ => new UserBuilder().Build());
        _sut = new ApproveWalletDebitHandler(
            _debitRequestRepository,
            _walletRepository,
            _userRepository,
            _distributedLock,
            DateTimeProvider,
            CurrentUserService);
    }

    [Fact]
    public async Task Handle_WhenDebitRequestNotFound_ReturnsNotFound()
    {
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(ownerId.Value);
        var command = new ApproveWalletDebitCommand(Guid.NewGuid());
        _debitRequestRepository.GetByIdAsync(Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>())
            .Returns((WalletDebitRequest?)null);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenCurrentUserIsNotOwner_ReturnsForbidden()
    {
        var ownerId = UserId.NewId();
        var otherUserId = UserId.NewId();
        CurrentUserService.UserId.Returns(otherUserId.Value);

        var (_, request) = new WalletDebitRequestBuilder().WithOwner(ownerId).Build();
        _debitRequestRepository.GetByIdAsync(Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(request);

        var result = await _sut.Handle(new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Forbidden);
    }

    [Fact]
    public async Task Handle_WhenLockNotAcquired_ReturnsConflict()
    {
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(ownerId.Value);

        var (_, request) = new WalletDebitRequestBuilder().WithOwner(ownerId).Build();
        _debitRequestRepository.GetByIdAsync(Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(request);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns((ILockHandle?)null);

        var result = await _sut.Handle(new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
    }

    [Fact]
    public async Task Handle_WhenLockHandleIsNotAcquired_ReturnsConflict()
    {
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(ownerId.Value);

        var (_, request) = new WalletDebitRequestBuilder().WithOwner(ownerId).Build();
        _debitRequestRepository.GetByIdAsync(Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(request);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new FakeLockHandle("wallet", isAcquired: false));

        var result = await _sut.Handle(new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.Conflict);
    }

    [Fact]
    public async Task Handle_WhenWalletNotFound_ReturnsNotFound()
    {
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(ownerId.Value);
        var (_, request) = new WalletDebitRequestBuilder().WithOwner(ownerId).Build();
        _debitRequestRepository.GetByIdAsync(Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(request);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new FakeLockHandle("wallet", true));
        _walletRepository.GetWithDebitRequestAsync(Arg.Any<UserId>(), Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>())
            .Returns((Wallets?)null);

        var result = await _sut.Handle(new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenValid_ApprovesRequestAndReturnsSuccess()
    {
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(ownerId.Value);
        var (wallet, request) = new WalletDebitRequestBuilder().WithOwner(ownerId).WithInitialBalance(500_000m).WithAmount(100_000m).Build();
        _debitRequestRepository.GetByIdAsync(Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(request);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new FakeLockHandle("wallet", true));
        _walletRepository.GetWithDebitRequestAsync(Arg.Any<UserId>(), Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        result.ShouldBeSuccess();
        wallet.Balance.Amount.ShouldBe(400_000m);
        _walletRepository.Received(1).Update(wallet);
        await UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenRequestAlreadyApproved_ReturnsFailure()
    {
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(ownerId.Value);
        var (wallet, request) = new WalletDebitRequestBuilder().WithOwner(ownerId).WithInitialBalance(500_000m).WithAmount(100_000m).Build();
        wallet.ApproveDebitRequest(request.Id, ownerId, TestClock.UtcNow);

        _debitRequestRepository.GetByIdAsync(Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(request);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new FakeLockHandle("wallet", true));
        _walletRepository.GetWithDebitRequestAsync(Arg.Any<UserId>(), Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenRequestIsExpired_ReturnsExpiredFailureWithoutMutation()
    {
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(ownerId.Value);
        var (wallet, request) = new WalletDebitRequestBuilder()
            .WithOwner(ownerId)
            .WithInitialBalance(500_000m)
            .WithAmount(100_000m)
            .WithExpiry(TimeSpan.FromSeconds(-1))
            .Build();
        _debitRequestRepository.GetByIdAsync(Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(request);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new FakeLockHandle("wallet", true));
        _walletRepository.GetWithDebitRequestAsync(Arg.Any<UserId>(), Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("مهلت پاسخ به این درخواست به پایان رسیده است.");
        request.Status.ShouldBe(WalletDebitRequestStatus.Pending);
        wallet.ReservedBalance.Amount.ShouldBe(100_000m);
        wallet.Balance.Amount.ShouldBe(500_000m);
        _walletRepository.DidNotReceiveWithAnyArgs().Update(default!);
    }

    [Fact]
    public async Task Handle_WhenRequestWasExpiredByJob_ReturnsSameExpiredFailureWithoutMutation()
    {
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(ownerId.Value);
        var (wallet, request) = new WalletDebitRequestBuilder()
            .WithOwner(ownerId)
            .WithInitialBalance(500_000m)
            .WithAmount(100_000m)
            .WithExpiry(TimeSpan.FromSeconds(-1))
            .Build();
        wallet.ExpireDebitRequest(request.Id, TestClock.UtcNow);
        _debitRequestRepository.GetByIdAsync(Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(request);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new FakeLockHandle("wallet", true));
        _walletRepository.GetWithDebitRequestAsync(Arg.Any<UserId>(), Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("مهلت پاسخ به این درخواست به پایان رسیده است.");
        request.Status.ShouldBe(WalletDebitRequestStatus.Expired);
        wallet.ReservedBalance.Amount.ShouldBe(0m);
        wallet.Balance.Amount.ShouldBe(500_000m);
        _walletRepository.DidNotReceiveWithAnyArgs().Update(default!);
    }

    [Fact]
    public async Task Handle_WhenOwnerIsInactive_RejectsApprovalWithoutDebit()
    {
        var ownerId = UserId.NewId();
        CurrentUserService.UserId.Returns(ownerId.Value);
        var inactive = new UserBuilder().Build();
        inactive.Deactivate();
        _userRepository.GetByIdAsync(ownerId, Arg.Any<CancellationToken>()).Returns(inactive);
        var (wallet, request) = new WalletDebitRequestBuilder()
            .WithOwner(ownerId)
            .WithInitialBalance(500_000m)
            .WithAmount(100_000m)
            .Build();
        _debitRequestRepository.GetByIdAsync(Arg.Any<WalletDebitRequestId>(), Arg.Any<CancellationToken>()).Returns(request);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new FakeLockHandle("wallet", true));

        var result = await _sut.Handle(new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe(WalletOwnerActivityPolicy.InactiveOwnerMessage);
        wallet.Balance.Amount.ShouldBe(500_000m);
        await _walletRepository.DidNotReceiveWithAnyArgs().GetWithDebitRequestAsync(default!, default!, default);
        _walletRepository.DidNotReceiveWithAnyArgs().Update(default!);
    }
}

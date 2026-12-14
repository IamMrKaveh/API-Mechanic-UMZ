using Application.Wallet.Features.Commands.CancelWithdrawal;
using Domain.User.ValueObjects;
using Domain.Wallet.Aggregates;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using Domain.Wallet.ValueObjects;
using SharedKernel.Abstractions.Interfaces;
using Wallets = Domain.Wallet.Aggregates.Wallet;

namespace Tests.Application.Wallet.Features.Commands.CancelWithdrawal;

public sealed class CancelWithdrawalHandlerTests : HandlerTestBase
{
    private readonly IWalletWithdrawalRepository _withdrawalRepository = Substitute.For<IWalletWithdrawalRepository>();
    private readonly IWalletRepository _walletRepository = Substitute.For<IWalletRepository>();
    private readonly CancelWithdrawalHandler _sut;

    public CancelWithdrawalHandlerTests()
    {

        _sut = new CancelWithdrawalHandler(_withdrawalRepository, _walletRepository, AuditService, DateTimeProvider, CurrentUserService);
    }

    [Fact]
    public async Task Handle_WhenWithdrawalNotFound_ReturnsNotFound()
    {
        var userId = UserId.NewId();
        CurrentUserService.UserId.Returns(userId.Value);
        _withdrawalRepository.GetByIdForUpdateAsync(Arg.Any<WalletWithdrawalRequestId>(), Arg.Any<CancellationToken>())
            .Returns((WalletWithdrawalRequest?)null);

        var result = await _sut.Handle(new CancelWithdrawalCommand(Guid.NewGuid()), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenCallerIsNotOwner_ReturnsFailure()
    {
        var ownerId = UserId.NewId();
        var otherUserId = UserId.NewId();
        CurrentUserService.UserId.Returns(otherUserId.Value);
        var withdrawal = new WalletWithdrawalRequestBuilder().WithUserId(ownerId).Build();
        _withdrawalRepository.GetByIdForUpdateAsync(Arg.Any<WalletWithdrawalRequestId>(), Arg.Any<CancellationToken>())
            .Returns(withdrawal);

        var result = await _sut.Handle(new CancelWithdrawalCommand(withdrawal.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenWalletNotFound_ReturnsNotFound()
    {
        var userId = UserId.NewId();
        CurrentUserService.UserId.Returns(userId.Value);
        var withdrawal = new WalletWithdrawalRequestBuilder().WithUserId(userId).Build();
        _withdrawalRepository.GetByIdForUpdateAsync(Arg.Any<WalletWithdrawalRequestId>(), Arg.Any<CancellationToken>())
            .Returns(withdrawal);
        _walletRepository.GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns((Wallets?)null);

        var result = await _sut.Handle(new CancelWithdrawalCommand(withdrawal.Id.Value), CancellationToken.None);

        result.ShouldFailWithType(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenValid_ReleasesReservationCancelsWithdrawalAndReturnsSuccess()
    {
        var userId = UserId.NewId();
        CurrentUserService.UserId.Returns(userId.Value);

        var wallet = new WalletBuilder().WithOwnerId(userId).Build();
        wallet.Credit(Money.Create(500_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        var reservationId = WalletReservationId.NewId();
        wallet.CreateReservation(reservationId, Money.Create(100_000m), "withdrawal-request", TestClock.UtcNow);

        var withdrawal = new WalletWithdrawalRequestBuilder()
            .WithUserId(userId)
            .WithAmount(100_000m)
            .WithReservationId(reservationId)
            .Build();

        _withdrawalRepository.GetByIdForUpdateAsync(Arg.Any<WalletWithdrawalRequestId>(), Arg.Any<CancellationToken>())
            .Returns(withdrawal);
        _walletRepository.GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(new CancelWithdrawalCommand(withdrawal.Id.Value), CancellationToken.None);

        result.ShouldBeSuccess();
        withdrawal.Status.ShouldBe(WalletWithdrawalStatus.Cancelled);
        wallet.AvailableBalance.Amount.ShouldBe(500_000m);
        _walletRepository.Received(1).Update(wallet);
        _withdrawalRepository.Received(1).Update(withdrawal);
        await AuditService.Received(1).LogSecurityEventAsync(
            "WithdrawalCancelled",
            Arg.Any<string>(),
            Arg.Any<IpAddress>(),
            Arg.Any<UserId>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenWithdrawalNotPending_ReturnsFailure()
    {
        var userId = UserId.NewId();
        CurrentUserService.UserId.Returns(userId.Value);

        var wallet = new WalletBuilder().WithOwnerId(userId).Build();
        wallet.Credit(Money.Create(500_000m), "seed", Guid.NewGuid().ToString(), TestClock.UtcNow, Guid.NewGuid().ToString("N"));
        var reservationId = WalletReservationId.NewId();
        wallet.CreateReservation(reservationId, Money.Create(100_000m), "withdrawal-request", TestClock.UtcNow);

        var withdrawal = new WalletWithdrawalRequestBuilder()
            .WithUserId(userId)
            .WithAmount(100_000m)
            .WithReservationId(reservationId)
            .Build();
        withdrawal.Approve(userId, TestClock.UtcNow);

        _withdrawalRepository.GetByIdForUpdateAsync(Arg.Any<WalletWithdrawalRequestId>(), Arg.Any<CancellationToken>())
            .Returns(withdrawal);
        _walletRepository.GetByUserIdForUpdateAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(wallet);

        var result = await _sut.Handle(new CancelWithdrawalCommand(withdrawal.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }
}

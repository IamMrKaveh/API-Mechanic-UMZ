using Application.Wallet.Features.Commands.CreditWallet;
using Application.Wallet.Features.Commands.DebitWallet;
using Application.Wallet.Features.Commands.RejectWalletDebit;
using Application.Wallet.Features.Commands.ReleaseWalletReservation;
using Application.Wallet.Features.Queries.GetWalletBalance;
using Application.Wallet.Features.Shared;
using Domain.Wallet.Enums;
using Domain.Wallet.ValueObjects;
using Infrastructure.Persistence;
using Infrastructure.User.Repositories;
using Infrastructure.Wallet.Repositories;

namespace Tests.Integration.Wallet;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class WalletInactiveOwnerIntegrationTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private static readonly DateTime FixedNow = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    [SkippableFact]
    public async Task SettlementsAndDisplay_WhenOwnerIsInactive_AreAllowed()
    {
        var user = await SeedUserAsync();
        var (wallet, request) = new WalletDebitRequestBuilder()
            .WithOwner(user.Id)
            .WithInitialBalance(500_000m)
            .WithAmount(100_000m)
            .WithExpiry(TimeSpan.FromHours(2))
            .Build(FixedNow);
        var reservationId = WalletReservationId.NewId();
        wallet.CreateReservation(
            reservationId,
            Money.Create(50_000m),
            "settlement-test",
            FixedNow,
            FixedNow.AddHours(1));
        wallet.ClearDomainEvents();
        Context.Wallets.Add(wallet);
        await Context.SaveChangesAsync();
        user.Deactivate();
        Context.Users.Update(user);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        DateTimeProvider.UtcNow.Returns(FixedNow);
        var unitOfWork = new UnitOfWork(Context, new PostCommitActions(), Substitute.For<ILogger<UnitOfWork>>());
        var currentUser = BuildCurrentUser(user.Id.Value);
        var distributedLock = BuildLock();

        var releaseResult = await new ReleaseWalletReservationHandler(
            new WalletRepository(Context), DateTimeProvider, AuditService).Handle(
                new ReleaseWalletReservationCommand(user.Id.Value, reservationId.Value),
                CancellationToken.None);
        releaseResult.IsSuccess.ShouldBeTrue();
        await unitOfWork.SaveChangesAsync();

        var rejectResult = await new RejectWalletDebitHandler(
            new WalletDebitRequestRepository(Context),
            new WalletRepository(Context),
            distributedLock,
            DateTimeProvider,
            currentUser).Handle(
                new RejectWalletDebitCommand(request.Id.Value, "settlement"),
                CancellationToken.None);
        rejectResult.IsSuccess.ShouldBeTrue();
        await unitOfWork.SaveChangesAsync();

        var balanceResult = await new GetWalletBalanceHandler(
            new WalletRepository(Context), unitOfWork, DateTimeProvider, currentUser).Handle(
                new GetWalletBalanceQuery(user.Id.Value), CancellationToken.None);
        balanceResult.IsSuccess.ShouldBeTrue();
        balanceResult.Value.CurrentBalance.ShouldBe(500_000m);
        balanceResult.Value.ReservedBalance.ShouldBe(0m);

        var refundCommand = new CreditWalletCommand(
            user.Id.Value,
            25_000m,
            WalletTransactionType.Refund,
            WalletReferenceType.System,
            $"refund-{Guid.NewGuid():N}",
            $"refund-{Guid.NewGuid():N}",
            Description: "refund settlement");
        var refundResult = await new CreditWalletHandler(
            new WalletRepository(Context),
            new WalletLedgerRepository(Context),
            new UserRepository(Context),
            distributedLock,
            AuditService,
            DateTimeProvider,
            currentUser).Handle(refundCommand, CancellationToken.None);
        refundResult.IsSuccess.ShouldBeTrue();
        await unitOfWork.SaveChangesAsync();

        await using var verify = Fixture.CreateContext();
        var persisted = await verify.Wallets
            .Include(item => item.DebitRequests)
            .Include(item => item.Reservations)
            .SingleAsync(item => item.Id == wallet.Id);
        persisted.Balance.Amount.ShouldBe(525_000m);
        persisted.ReservedBalance.Amount.ShouldBe(0m);
        persisted.DebitRequests.Single(item => item.Id == request.Id).Status
            .ShouldBe(WalletDebitRequestStatus.Rejected);
    }

    [SkippableFact]
    public async Task NewCreditAndDebit_WhenOwnerIsInactive_AreRejected()
    {
        var user = await SeedUserAsync();
        var wallet = new WalletBuilder().WithOwnerId(user.Id).Build();
        wallet.Credit(Money.Create(500_000m), "seed", "seed", FixedNow);
        wallet.ClearDomainEvents();
        Context.Wallets.Add(wallet);
        await Context.SaveChangesAsync();
        user.Deactivate();
        Context.Users.Update(user);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        var currentUser = BuildCurrentUser(user.Id.Value);
        var distributedLock = BuildLock();

        var creditResult = await new CreditWalletHandler(
            new WalletRepository(Context),
            new WalletLedgerRepository(Context),
            new UserRepository(Context),
            distributedLock,
            AuditService,
            DateTimeProvider,
            currentUser).Handle(
                new CreditWalletCommand(
                    user.Id.Value,
                    25_000m,
                    WalletTransactionType.Credit,
                    WalletReferenceType.System,
                    "new-credit",
                    "new-credit"),
                CancellationToken.None);
        var debitResult = await new DebitWalletHandler(
            new WalletRepository(Context),
            new WalletLedgerRepository(Context),
            new UserRepository(Context),
            AuditService,
            currentUser,
            DateTimeProvider,
            distributedLock).Handle(
                new DebitWalletCommand(
                    user.Id.Value,
                    25_000m,
                    WalletTransactionType.Debit,
                    WalletReferenceType.System,
                    "new-debit"),
                CancellationToken.None);

        creditResult.IsFailure.ShouldBeTrue();
        debitResult.IsFailure.ShouldBeTrue();
        creditResult.Error.Message.ShouldBe(WalletOwnerActivityPolicy.InactiveOwnerMessage);
        debitResult.Error.Message.ShouldBe(WalletOwnerActivityPolicy.InactiveOwnerMessage);
        await using var verify = Fixture.CreateContext();
        (await verify.Wallets.SingleAsync(item => item.Id == wallet.Id)).Balance.Amount
            .ShouldBe(500_000m);
    }

    private ICurrentUserService BuildCurrentUser(Guid userId)
    {
        var currentUser = Substitute.For<ICurrentUserService>();
        currentUser.UserId.Returns(userId);
        currentUser.IsAdmin.Returns(false);
        return currentUser;
    }

    private static IDistributedLock BuildLock()
    {
        var distributedLock = Substitute.For<IDistributedLock>();
        distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var handle = Substitute.For<ILockHandle>();
                handle.IsAcquired.Returns(true);
                return handle;
            });
        return distributedLock;
    }
}

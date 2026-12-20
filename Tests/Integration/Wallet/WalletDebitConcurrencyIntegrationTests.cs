using Application.Wallet.Features.Commands.ApproveWalletDebit;
using Domain.Wallet.Entities;
using Domain.Wallet.Enums;
using Infrastructure.Persistence;
using Infrastructure.User.Repositories;
using Infrastructure.Wallet.Repositories;
using MediatR;

namespace Tests.Integration.Wallet;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class WalletDebitConcurrencyIntegrationTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private static readonly DateTime FixedNow = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    [SkippableFact]
    public async Task ApproveAsync_WhenTwoRequestsRaceOnOneWallet_DebitsOnlyOnce()
    {
        var user = await SeedUserAsync();
        var (wallet, request) = new WalletDebitRequestBuilder()
            .WithOwner(user.Id)
            .WithInitialBalance(500_000m)
            .WithAmount(100_000m)
            .WithExpiry(TimeSpan.FromHours(2))
            .Build(FixedNow);
        wallet.ClearDomainEvents();
        Context.Wallets.Add(wallet);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        DateTimeProvider.UtcNow.Returns(FixedNow);

        await using var firstContext = Fixture.CreateContext();
        await using var secondContext = Fixture.CreateContext();
        await firstContext.Set<WalletDebitRequest>().SingleAsync(item => item.Id == request.Id);
        await secondContext.Set<WalletDebitRequest>().SingleAsync(item => item.Id == request.Id);
        var ready = 0;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<ServiceResult<Unit>> ApproveAsync(DBContext context)
        {
            var currentUser = Substitute.For<ICurrentUserService>();
            currentUser.UserId.Returns(user.Id.Value);
            var distributedLock = Substitute.For<IDistributedLock>();
            distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
                .Returns(_ =>
                {
                    var handle = Substitute.For<ILockHandle>();
                    handle.IsAcquired.Returns(true);
                    return handle;
                });
            var handler = new ApproveWalletDebitHandler(
                new WalletDebitRequestRepository(context),
                new WalletRepository(context),
                new UserRepository(context),
                distributedLock,
                DateTimeProvider,
                currentUser);
            var unitOfWork = new UnitOfWork(context, new PostCommitActions(), Substitute.For<ILogger<UnitOfWork>>());

            if (Interlocked.Increment(ref ready) == 2)
                start.SetResult();
            await start.Task;

            return await unitOfWork.ExecuteTransactionAsync(async cancellationToken =>
            {
                var result = await handler.Handle(
                    new ApproveWalletDebitCommand(request.Id.Value), cancellationToken);
                if (result.IsSuccess)
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                return result;
            }, result => result.IsSuccess, CancellationToken.None);
        }

        var outcomes = await Task.WhenAll(
            ApproveAsync(firstContext),
            ApproveAsync(secondContext));

        outcomes.Count(result => result.IsSuccess).ShouldBe(1);
        await using var verify = Fixture.CreateContext();
        var persistedWallet = await verify.Wallets.SingleAsync(item => item.Id == wallet.Id);
        persistedWallet.Balance.Amount.ShouldBe(400_000m);
        var persistedRequest = await verify.Set<WalletDebitRequest>().SingleAsync(item => item.Id == request.Id);
        persistedRequest.Status.ShouldBe(WalletDebitRequestStatus.Approved);
        (await verify.OutboxMessages.CountAsync(message =>
            message.Type.Contains("WalletDebitedEvent"))).ShouldBe(1);
    }
}

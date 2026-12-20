using Application.Wallet.Features.Commands.ApproveWalletDebit;
using Application.Wallet.Features.Commands.RejectWalletDebit;
using Application.Wallet.Features.Commands.ReleaseWalletReservation;
using Domain.Wallet.Entities;
using Domain.Wallet.Enums;
using Domain.Wallet.ValueObjects;
using Infrastructure.BackgroundJobs;
using Infrastructure.BackgroundJobs.Options;
using Infrastructure.Persistence;
using Infrastructure.User.Repositories;
using Infrastructure.Wallet.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Tests.Infrastructure.BackgroundJobs;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class WalletDebitRequestExpiryJobTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private static readonly DateTime FixedNow = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    protected override Task OnInitializeAsync()
    {
        DateTimeProvider.UtcNow.Returns(FixedNow);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var handle = Substitute.For<ILockHandle>();
                handle.IsAcquired.Returns(true);
                return handle;
            });
        return Task.CompletedTask;
    }

    [SkippableFact]
    public async Task ExecuteAsync_WithExpiredRequest_ExpiresReleasesAndSecondRunIsNoOp()
    {
        var (user, wallet, request) = await SeedDebitRequestAsync(TimeSpan.FromSeconds(-1));

        await RunJobOnceAsync();
        await RunJobOnceAsync();

        await using var verify = Fixture.CreateContext();
        var persisted = await LoadWalletAsync(verify, wallet.Id);
        persisted.DebitRequests.Single(item => item.Id == request.Id).Status
            .ShouldBe(WalletDebitRequestStatus.Expired);
        persisted.Reservations.Single(item => item.Id == request.ReservationId).Status
            .ShouldBe(WalletReservationStatus.Released);
        persisted.Balance.Amount.ShouldBe(500_000m);
        (await verify.OutboxMessages.CountAsync(message =>
            message.Type.Contains("WalletReservationReleasedEvent"))).ShouldBe(1);

        var approval = await BuildApproveHandler(user).Handle(
            new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        approval.IsFailure.ShouldBeTrue();
        approval.Error.Message.ShouldBe("مهلت پاسخ به این درخواست به پایان رسیده است.");
        await _distributedLock.Received().AcquireAsync(
            "jobs:wallet-debit-request-expiry",
            TimeSpan.FromMinutes(10),
            Arg.Any<CancellationToken>());
        await _distributedLock.Received().AcquireAsync(
            $"wallet:{user.Id.Value:N}",
            TimeSpan.FromMinutes(10),
            Arg.Any<CancellationToken>());
    }

    [SkippableFact]
    public async Task ExecuteAsync_WithInactiveOwner_IgnoresOwnerFilterAndExpiresRequest()
    {
        var (user, wallet, request) = await SeedDebitRequestAsync(TimeSpan.FromSeconds(-1));
        user.Deactivate();
        Context.Users.Update(user);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        await RunJobOnceAsync();

        await using var verify = Fixture.CreateContext();
        var persisted = await LoadWalletAsync(verify, wallet.Id);
        persisted.DebitRequests.Single(item => item.Id == request.Id).Status
            .ShouldBe(WalletDebitRequestStatus.Expired);
        persisted.Reservations.Single(item => item.Id == request.ReservationId).Status
            .ShouldBe(WalletReservationStatus.Released);
    }

    [SkippableFact]
    public async Task ApproveAsync_WhenRequestIsExpired_LeavesDatabaseUnchanged()
    {
        var (user, wallet, request) = await SeedDebitRequestAsync(TimeSpan.FromSeconds(-1));

        var result = await BuildApproveHandler(user).Handle(
            new ApproveWalletDebitCommand(request.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("مهلت پاسخ به این درخواست به پایان رسیده است.");
        await using var verify = Fixture.CreateContext();
        var persisted = await LoadWalletAsync(verify, wallet.Id);
        persisted.DebitRequests.Single(item => item.Id == request.Id).Status
            .ShouldBe(WalletDebitRequestStatus.Pending);
        persisted.DebitRequests.Single(item => item.Id == request.Id).RespondedAt
            .ShouldBeNull();
        persisted.Reservations.Single(item => item.Id == request.ReservationId).Status
            .ShouldBe(WalletReservationStatus.Active);
        persisted.Balance.Amount.ShouldBe(500_000m);
    }

    [SkippableFact]
    public async Task ExecuteAsync_WhenReservationWasReleasedByExistingPath_DoesNotReleaseTwice()
    {
        var (user, wallet, request) = await SeedDebitRequestAsync(TimeSpan.FromSeconds(-1));
        var releaseHandler = new ReleaseWalletReservationHandler(
            new WalletRepository(Context), DateTimeProvider, AuditService);
        var released = await releaseHandler.Handle(
            new ReleaseWalletReservationCommand(user.Id.Value, request.ReservationId.Value),
            CancellationToken.None);
        released.IsSuccess.ShouldBeTrue();
        await new UnitOfWork(Context, new PostCommitActions(), Substitute.For<ILogger<UnitOfWork>>()).SaveChangesAsync();
        Context.ChangeTracker.Clear();

        await RunJobOnceAsync();

        await using var verify = Fixture.CreateContext();
        var persisted = await LoadWalletAsync(verify, wallet.Id);
        persisted.DebitRequests.Single(item => item.Id == request.Id).Status
            .ShouldBe(WalletDebitRequestStatus.Expired);
        persisted.Reservations.Single(item => item.Id == request.ReservationId).Status
            .ShouldBe(WalletReservationStatus.Released);
        (await verify.OutboxMessages.CountAsync(message =>
            message.Type.Contains("WalletReservationReleasedEvent"))).ShouldBe(1);
    }

    [SkippableFact]
    public async Task ActiveRequests_ApproveRejectAndCancel_RemainRegressionSafe()
    {
        var (user, wallet, approveRequest) = await SeedDebitRequestAsync(TimeSpan.FromHours(2));
        wallet = await LoadWalletAsync(Context, wallet.Id);
        var (_, rejectRequest) = new WalletDebitRequestBuilder()
            .WithExistingWallet(wallet)
            .WithExpiry(TimeSpan.FromHours(2))
            .Build(FixedNow);
        var (_, cancelRequest) = new WalletDebitRequestBuilder()
            .WithExistingWallet(wallet)
            .WithExpiry(TimeSpan.FromHours(2))
            .Build(FixedNow);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var approved = await BuildApproveHandler(user).Handle(
            new ApproveWalletDebitCommand(approveRequest.Id.Value), CancellationToken.None);
        approved.IsSuccess.ShouldBeTrue();
        var afterApproval = await LoadWalletAsync(Context, wallet.Id);
        afterApproval.Balance.Amount.ShouldBe(400_000m);
        await Context.SaveChangesAsync();
        var rejected = await BuildRejectHandler(user).Handle(
            new RejectWalletDebitCommand(rejectRequest.Id.Value, "reviewed"),
            CancellationToken.None);
        rejected.IsSuccess.ShouldBeTrue();
        await Context.SaveChangesAsync();
        var loadedForCancel = await LoadWalletAsync(Context, wallet.Id);
        loadedForCancel.Balance.Amount.ShouldBe(400_000m);
        loadedForCancel.CancelDebitRequest(cancelRequest.Id, user.Id, FixedNow);
        loadedForCancel.Balance.Amount.ShouldBe(400_000m);
        await Context.SaveChangesAsync();

        approved.IsSuccess.ShouldBeTrue();
        rejected.IsSuccess.ShouldBeTrue();
        await using var verify = Fixture.CreateContext();
        var persisted = await LoadWalletAsync(verify, wallet.Id);
        persisted.DebitRequests.Single(item => item.Id == approveRequest.Id).Status
            .ShouldBe(WalletDebitRequestStatus.Approved);
        persisted.DebitRequests.Single(item => item.Id == rejectRequest.Id).Status
            .ShouldBe(WalletDebitRequestStatus.Rejected);
        persisted.DebitRequests.Single(item => item.Id == cancelRequest.Id).Status
            .ShouldBe(WalletDebitRequestStatus.Cancelled);
        persisted.Reservations
            .Where(item => item.Status != WalletReservationStatus.Released)
            .Select(item => $"{item.Id.Value}:{item.Status}")
            .ShouldBeEmpty();
        persisted.Balance.Amount.ShouldBe(400_000m);
    }

    private ApproveWalletDebitHandler BuildApproveHandler(global::Domain.User.Aggregates.User user)
    {
        _currentUser.UserId.Returns(user.Id.Value);
        return new ApproveWalletDebitHandler(
            new WalletDebitRequestRepository(Context),
            new WalletRepository(Context),
            new UserRepository(Context),
            _distributedLock,
            DateTimeProvider,
            _currentUser);
    }

    private RejectWalletDebitHandler BuildRejectHandler(global::Domain.User.Aggregates.User user)
    {
        _currentUser.UserId.Returns(user.Id.Value);
        return new RejectWalletDebitHandler(
            new WalletDebitRequestRepository(Context),
            new WalletRepository(Context),
            _distributedLock,
            DateTimeProvider,
            _currentUser);
    }

    private WalletDebitRequestExpiryJob BuildJob()
    {
        DateTimeProvider.UtcNow.Returns(FixedNow);
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var handle = Substitute.For<ILockHandle>();
                handle.IsAcquired.Returns(true);
                return handle;
            });

        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        var scope = Substitute.For<IServiceScope>();
        var provider = Substitute.For<IServiceProvider>();
        scopeFactory.CreateScope().Returns(scope);
        scope.ServiceProvider.Returns(provider);
        provider.GetService(typeof(DBContext)).Returns(Context);
        provider.GetService(typeof(IDistributedLock)).Returns(_distributedLock);
        provider.GetService(typeof(IAuditService)).Returns(AuditService);
        provider.GetService(typeof(IUnitOfWork)).Returns(_ =>
            new UnitOfWork(Context, new PostCommitActions(), Substitute.For<ILogger<UnitOfWork>>()));

        return new WalletDebitRequestExpiryJob(
            scopeFactory,
            Microsoft.Extensions.Options.Options.Create(new WalletDebitRequestExpiryOptions
            {
                CheckIntervalMinutes = 5,
                LockExpiryMinutes = 10,
                BatchSize = 50
            }),
            DateTimeProvider);
    }

    private async Task RunJobOnceAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        AuditService.LogInformationAsync(
                Arg.Is<string>(message => message!.Contains("Wallet Debit Request Expiry completed")),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                cts.Cancel();
                return Task.CompletedTask;
            });
        var job = BuildJob();

        try { await job.StartAsync(cts.Token); }
        catch (OperationCanceledException) { }

        if (job.ExecuteTask is not null)
        {
            try { await job.ExecuteTask.WaitAsync(TimeSpan.FromSeconds(30)); }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException) { }
        }

        await job.StopAsync(CancellationToken.None);
        Context.ChangeTracker.Clear();
    }

    private async Task<(global::Domain.User.Aggregates.User user, global::Domain.Wallet.Aggregates.Wallet wallet, WalletDebitRequest request)> SeedDebitRequestAsync(
        TimeSpan expiry)
    {
        var user = await SeedUserAsync();
        var (wallet, request) = new WalletDebitRequestBuilder()
            .WithOwner(user.Id)
            .WithInitialBalance(500_000m)
            .WithAmount(100_000m)
            .WithExpiry(expiry)
            .Build(FixedNow);
        wallet.ClearDomainEvents();
        Context.Wallets.Add(wallet);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return (user, wallet, request);
    }

    private static Task<global::Domain.Wallet.Aggregates.Wallet> LoadWalletAsync(
        DBContext context,
        WalletId walletId)
        => context.Wallets
            .IgnoreQueryFilters()
            .Include(wallet => wallet.DebitRequests)
            .Include(wallet => wallet.Reservations)
            .SingleAsync(wallet => wallet.Id == walletId);
}

using Application.Cache.Contracts;
using Application.Wallet.Features.Commands.ReleaseWalletReservation;
using Application.Common.Behaviors;
using Domain.User.ValueObjects;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using Domain.Wallet.ValueObjects;
using Infrastructure.BackgroundJobs;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Interceptors;
using Infrastructure.Persistence.Outbox;
using Infrastructure.Wallet.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Abstractions.Interfaces;

namespace Tests.Integration.BackgroundJobs;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class WalletReservationExpiryJobIntegrationTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private static readonly DateTime FixedNow = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

    private DBContext CreateFreshContext()
    {
        var options = new DbContextOptionsBuilder<DBContext>()
            .UseNpgsql(Fixture.ConnectionString)
            .Options;

        return new DBContext(
            options,
            new AuditableEntityInterceptor(new TestClockDateTimeProvider()),
            new DomainEventInterceptor(new OutboxEventTypeRegistry(), NullLogger<DomainEventInterceptor>.Instance));
    }

    private ServiceProvider BuildRealProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddScoped(_ => CreateFreshContext());
        services.AddScoped<IWalletRepository>(sp => new WalletRepository(sp.GetRequiredService<DBContext>()));
        services.AddScoped<IPostCommitActions, PostCommitActions>();
        services.AddScoped<IUnitOfWork>(sp => new UnitOfWork(
            sp.GetRequiredService<DBContext>(),
            sp.GetRequiredService<IPostCommitActions>(),
            NullLogger<UnitOfWork>.Instance));
        services.AddScoped<IDatabaseConstraintClassifier, PostgresDatabaseConstraintClassifier>();
        services.AddScoped(_ => AuditService);
        services.AddScoped(_ => DateTimeProvider);
        services.AddScoped(_ => BuildLock());

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(ReleaseWalletReservationHandler).Assembly);
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
        });

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = false,
            ValidateOnBuild = false
        });
    }

    private IDistributedLock BuildLock()
    {
        var handle = Substitute.For<ILockHandle>();
        handle.IsAcquired.Returns(true);

        var distributedLock = Substitute.For<IDistributedLock>();
        distributedLock
            .AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(handle);

        return distributedLock;
    }

    private async Task<(Guid UserId, Guid ReservationId)> SeedReservationAsync(DateTime? expiresAt)
    {
        var user = await SeedUserAsync();
        var wallet = new WalletBuilder().WithOwnerId(user.Id).Build(FixedNow);
        wallet.Credit(Money.Create(1_000_000m, "IRT"), "seed", $"seed-{Guid.NewGuid():N}", FixedNow);
        var reservationId = WalletReservationId.NewId();
        wallet.CreateReservation(reservationId, Money.Create(100_000m, "IRT"), "test-hold", FixedNow, expiresAt);
        wallet.ClearDomainEvents();
        Context.Wallets.Add(wallet);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return (user.Id.Value, reservationId.Value);
    }

    private static async Task RunJobOnceAsync(WalletReservationExpiryJob job)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await job.StartAsync(cts.Token); } catch (OperationCanceledException) { }
        if (job.ExecuteTask is not null)
        {
            try { await job.ExecuteTask.WaitAsync(TimeSpan.FromSeconds(30)); }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException) { }
        }
        await job.StopAsync(CancellationToken.None);
    }

    [SkippableFact]
    public async Task ExecuteAsync_WithExpiredReservation_ReleasesItInTheDatabaseAndRestoresAvailableBalance()
    {
        var (userId, reservationId) = await SeedReservationAsync(FixedNow.AddMinutes(-1));
        DateTimeProvider.UtcNow.Returns(FixedNow);

        await using var provider = BuildRealProvider();
        var job = new WalletReservationExpiryJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            DateTimeProvider);

        await RunJobOnceAsync(job);

        await using var verifyContext = CreateFreshContext();
        var wallet = await verifyContext.Wallets
            .Include(w => w.Reservations)
            .SingleAsync(w => w.OwnerId == UserId.From(userId));

        var reservation = wallet.Reservations.Single(r => r.Id == WalletReservationId.From(reservationId));
        reservation.Status.ShouldBe(WalletReservationStatus.Released);
        wallet.AvailableBalance.Amount.ShouldBe(1_000_000m);

        await AuditService.DidNotReceive().LogSystemEventAsync(
            "WalletReservationExpiryItemError",
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [SkippableFact]
    public async Task ExecuteAsync_WithReservationWithoutExpiry_KeepsItActive()
    {
        var (userId, reservationId) = await SeedReservationAsync(expiresAt: null);
        DateTimeProvider.UtcNow.Returns(FixedNow);

        await using var provider = BuildRealProvider();
        var job = new WalletReservationExpiryJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            DateTimeProvider);

        await RunJobOnceAsync(job);

        await using var verifyContext = CreateFreshContext();
        var wallet = await verifyContext.Wallets
            .Include(w => w.Reservations)
            .SingleAsync(w => w.OwnerId == UserId.From(userId));

        var reservation = wallet.Reservations.Single(r => r.Id == WalletReservationId.From(reservationId));
        reservation.Status.ShouldBe(WalletReservationStatus.Active);
        wallet.AvailableBalance.Amount.ShouldBe(900_000m);
    }
}

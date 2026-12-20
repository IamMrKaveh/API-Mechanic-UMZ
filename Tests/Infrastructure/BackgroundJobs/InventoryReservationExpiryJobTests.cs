using Application.Cache.Contracts;
using Application.Inventory.Contracts;
using Domain.Inventory.Enums;
using Domain.Inventory.ValueObjects;
using Domain.Order.Interfaces;
using Domain.Variant.ValueObjects;
using Infrastructure.BackgroundJobs;
using Infrastructure.BackgroundJobs.Options;
using Infrastructure.Inventory.Repositories;
using Infrastructure.Inventory.Services;
using Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SharedKernel.Abstractions.Interfaces;
using Tests.TestInfrastructure.Base;

namespace Tests.Infrastructure.BackgroundJobs;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public class InventoryReservationExpiryJobTests(PostgresContainerFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>();
    private readonly IInventoryService _inventoryService = Substitute.For<IInventoryService>();

    private static readonly DateTime FixedNow = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

    private InventoryReservationExpiryJob BuildJob(
        int expiryMinutes = 30,
        IInventoryService? inventoryService = null)
    {
        var handle = Substitute.For<ILockHandle>();
        handle.IsAcquired.Returns(true);
        _distributedLock
            .AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(handle);
        DateTimeProvider.UtcNow.Returns(FixedNow);
        _inventoryService.RollbackReservationsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Success());

        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        var scope = Substitute.For<IServiceScope>();
        var provider = Substitute.For<IServiceProvider>();
        scopeFactory.CreateScope().Returns(scope);
        scope.ServiceProvider.Returns(provider);
        provider.GetService(typeof(DBContext)).Returns(Context);
        provider.GetService(typeof(IDistributedLock)).Returns(_distributedLock);
        provider.GetService(typeof(IInventoryService)).Returns(inventoryService ?? _inventoryService);
        provider.GetService(typeof(IAuditService)).Returns(AuditService);

        return new InventoryReservationExpiryJob(
            scopeFactory,
            Microsoft.Extensions.Options.Options.Create(new ReservationExpiryOptions { ExpiryMinutes = expiryMinutes }),
            DateTimeProvider);
    }

    private IInventoryService BuildRealInventoryService()
    {
        var repository = new InventoryRepository(Context);
        var unitOfWork = new UnitOfWork(Context, new PostCommitActions(), Substitute.For<ILogger<UnitOfWork>>());
        return new InventoryService(
            repository,
            Substitute.For<IOrderRepository>(),
            unitOfWork,
            AuditService,
            DateTimeProvider);
    }

    private async Task RunToCompletionAsync(InventoryReservationExpiryJob job, CancellationToken ct)
    {
        try { await job.StartAsync(ct); }
        catch (OperationCanceledException) { }

        if (job.ExecuteTask is not null)
        {
            try { await job.ExecuteTask.WaitAsync(TimeSpan.FromSeconds(30)); }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException) { }
        }

        await job.StopAsync(CancellationToken.None);
        Context.ChangeTracker.Clear();
    }

    private async Task<VariantId> SeedVariantAsync(CancellationToken ct = default)
    {
        var (brand, category) = await SeedBrandWithCategoryAsync(ct);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Expiry Product {suffix}")
            .WithSlug($"expiry-product-{suffix}")
            .WithBrandId(brand.Id)
            .WithCategoryId(category.Id)
            .Build();
        product.ClearDomainEvents();
        Context.Products.Add(product);
        await Context.SaveChangesAsync(ct);

        var variant = new ProductVariantBuilder()
            .WithProductId(product.Id)
            .WithSku($"SKU-{Guid.NewGuid():N}"[..20])
            .Build();
        variant.ClearDomainEvents();
        Context.ProductVariants.Add(variant);
        await Context.SaveChangesAsync(ct);
        return variant.Id;
    }

    private async Task<VariantId> SeedExpiredReservationAsync(
        string referenceNumber, DateTime createdAt, CancellationToken ct = default)
    {
        var (brand, category) = await SeedBrandWithCategoryAsync(ct);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Expiry Product {suffix}")
            .WithSlug($"expiry-product-{suffix}")
            .WithBrandId(brand.Id)
            .WithCategoryId(category.Id)
            .Build();
        product.ClearDomainEvents();
        Context.Products.Add(product);
        await Context.SaveChangesAsync(ct);

        var variant = new ProductVariantBuilder()
            .WithProductId(product.Id)
            .WithSku($"SKU-{Guid.NewGuid():N}"[..20])
            .Build();
        variant.ClearDomainEvents();
        Context.ProductVariants.Add(variant);
        await Context.SaveChangesAsync(ct);

        var entry = new StockLedgerEntryBuilder()
            .WithVariantId(variant.Id)
            .WithQuantity(3)
            .WithBalanceAfter(7)
            .WithReferenceNumber(referenceNumber)
            .BuildReserve();
        Context.StockLedgerEntries.Add(entry);
        await Context.SaveChangesAsync(ct);
        await Context.Database.ExecuteSqlAsync(
            $"UPDATE \"StockLedgerEntries\" SET \"CreatedAt\" = {createdAt} WHERE \"Id\" = {entry.Id.Value}");
        Context.ChangeTracker.Clear();
        return variant.Id;
    }

    [SkippableFact]
    public async Task ExecuteAsync_LogsStartMessage()
    {
        var job = BuildJob();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await job.StartAsync(cts.Token); }        catch (OperationCanceledException) { }
        if (job.ExecuteTask is not null)
        {
            try { await job.ExecuteTask.WaitAsync(TimeSpan.FromSeconds(30)); }
            catch (Exception ex) when (ex is OperationCanceledException || ex is TimeoutException) { }
        }
        await job.StopAsync(CancellationToken.None);

        await AuditService.Received(1).LogInformationAsync(
            "Inventory Reservation Expiry Service started.",
            Arg.Any<CancellationToken>());
    }

    [SkippableFact]
    public async Task ExecuteAsync_WithMultipleVariantsSameReference_RollsBackOnlyOnce()
    {
        await SeedExpiredReservationAsync("ORDER-EXP-1", FixedNow.AddHours(-2));
        await SeedExpiredReservationAsync("ORDER-EXP-1", FixedNow.AddHours(-2));
        var job = BuildJob(expiryMinutes: 30);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        await RunToCompletionAsync(job, cts.Token);

        await AuditService.DidNotReceiveWithAnyArgs().LogErrorAsync(default!, default);
        await _inventoryService.Received(1).RollbackReservationsAsync(
            "ORDER-EXP-1", Arg.Any<CancellationToken>());
    }

    [SkippableFact]
    public async Task ExecuteAsync_WithMultiVariantOrderAndCompetingReservation_PreservesOtherReservationAndIsIdempotent()
    {
        var variantV = await SeedVariantAsync();
        var variantW = await SeedVariantAsync();
        var inventoryV = new InventoryBuilder().WithVariantId(variantV).WithInitialStock(10).Build();
        var inventoryW = new InventoryBuilder().WithVariantId(variantW).WithInitialStock(10).Build();
        Context.Inventories.AddRange(inventoryV, inventoryW);
        await Context.SaveChangesAsync();
        var service = BuildRealInventoryService();
        (await service.ReserveStockForOrderAsync(
            [
                new StockReservationRequest(variantV, StockQuantity.Create(2), null),
                new StockReservationRequest(variantW, StockQuantity.Create(1), null)
            ], "ORDER-A", CancellationToken.None)).ShouldBeSuccess();
        (await service.ReserveStockForOrderAsync(
            [new StockReservationRequest(variantV, StockQuantity.Create(3), null)],
            "ORDER-B", CancellationToken.None)).ShouldBeSuccess();
        await Context.Database.ExecuteSqlAsync(
            $"UPDATE \"StockLedgerEntries\" SET \"CreatedAt\" = {FixedNow.AddHours(-2)} WHERE \"ReferenceNumber\" = 'ORDER-A'");
        Context.ChangeTracker.Clear();
        using var firstCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        await RunToCompletionAsync(BuildJob(inventoryService: service), firstCts.Token);

        await using (var verify = Fixture.CreateContext())
        {
            var v = await verify.Inventories.FirstAsync(i => i.VariantId == variantV);
            var w = await verify.Inventories.FirstAsync(i => i.VariantId == variantW);
            v.ReservedQuantity.Value.ShouldBe(3);
            w.ReservedQuantity.Value.ShouldBe(0);
            v.AvailableQuantity.ShouldBe(7);
            w.AvailableQuantity.ShouldBe(10);
        }

        using var secondCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await RunToCompletionAsync(BuildJob(inventoryService: service), secondCts.Token);

        await using var finalContext = Fixture.CreateContext();
        var finalV = await finalContext.Inventories.FirstAsync(i => i.VariantId == variantV);
        var finalW = await finalContext.Inventories.FirstAsync(i => i.VariantId == variantW);
        finalV.ReservedQuantity.Value.ShouldBe(3);
        finalW.ReservedQuantity.Value.ShouldBe(0);
        var releases = await finalContext.StockLedgerEntries
            .Where(e => e.ReferenceNumber == "ORDER-A" && e.EventType == StockEventType.ReservationRelease)
            .CountAsync();
        releases.ShouldBe(2);
    }

    [SkippableFact]
    public async Task ExecuteAsync_WithUnlimitedVariant_ClosesReservationOnce()
    {
        var variantId = await SeedVariantAsync();
        var inventory = new InventoryBuilder().WithVariantId(variantId).AsUnlimited().Build();
        Context.Inventories.Add(inventory);
        await Context.SaveChangesAsync();
        var service = BuildRealInventoryService();
        (await service.ReserveStockForOrderAsync(
            [new StockReservationRequest(variantId, StockQuantity.Create(2), null)],
            "ORDER-UNLIMITED", CancellationToken.None)).ShouldBeSuccess();
        await Context.Database.ExecuteSqlAsync(
            $"UPDATE \"StockLedgerEntries\" SET \"CreatedAt\" = {FixedNow.AddHours(-2)} WHERE \"ReferenceNumber\" = 'ORDER-UNLIMITED'");
        Context.ChangeTracker.Clear();
        using var firstCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        await RunToCompletionAsync(BuildJob(inventoryService: service), firstCts.Token);
        using var secondCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await RunToCompletionAsync(BuildJob(inventoryService: service), secondCts.Token);

        await using var verify = Fixture.CreateContext();
        var releases = await verify.StockLedgerEntries
            .Where(e => e.ReferenceNumber == "ORDER-UNLIMITED" && e.EventType == StockEventType.ReservationRelease)
            .CountAsync();
        releases.ShouldBe(1);
        var commits = await verify.StockLedgerEntries
            .Where(e => e.ReferenceNumber == "ORDER-UNLIMITED" && e.EventType == StockEventType.ReservationCommit)
            .CountAsync();
        commits.ShouldBe(0);
    }

    [SkippableFact]
    public async Task ExecuteAsync_WithMoreThanBatchSize_ProcessesEveryMismatchWithoutStarvingReferences()
    {
        var variantId = await SeedVariantAsync();
        var inventory = new InventoryBuilder().WithVariantId(variantId).WithInitialStock(200).Build();
        Context.Inventories.Add(inventory);
        await Context.SaveChangesAsync();
        inventory.ReserveStock(StockQuantity.Create(3), "ORDER-BATCH-000", TestClock.UtcNow);
        for (var index = 1; index <= 100; index++)
        {
            inventory.ReserveStock(StockQuantity.Create(1), $"ORDER-BATCH-{index:000}", TestClock.UtcNow);
        }
        inventory.ReservedQuantity.GetType().GetProperty("Value")!.SetValue(inventory.ReservedQuantity, 0);
        await Context.SaveChangesAsync();
        await Context.Database.ExecuteSqlAsync(
            $"UPDATE \"StockLedgerEntries\" SET \"CreatedAt\" = {FixedNow.AddHours(-2)} WHERE \"ReferenceNumber\" LIKE 'ORDER-BATCH-%'");
        Context.ChangeTracker.Clear();
        (await Context.Inventories.CountAsync()).ShouldBe(1);
        (await Context.StockLedgerEntries.CountAsync()).ShouldBe(102);
        var references = await Context.StockLedgerEntries
            .Select(e => e.ReferenceNumber)
            .Distinct()
            .ToListAsync();
        references.ShouldContain("ORDER-BATCH-000");
        var loaded = await Context.Inventories
            .Include(i => i.LedgerEntries.Where(e => e.ReferenceNumber == "ORDER-BATCH-000"))
            .Where(i => i.LedgerEntries.Any(e => e.ReferenceNumber == "ORDER-BATCH-000"))
            .ToListAsync();
        loaded.Single().GetOutstandingReservationQuantity("ORDER-BATCH-000").ShouldBe(3);
        var service = BuildRealInventoryService();
        using var firstCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await RunToCompletionAsync(BuildJob(inventoryService: service), firstCts.Token);
        await AuditService.Received(100).LogWarningAsync(
            Arg.Is<string>(message => message!.Contains("requires manual review")), Arg.Any<CancellationToken>());
        using var secondCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await RunToCompletionAsync(BuildJob(inventoryService: service), secondCts.Token);

        await AuditService.DidNotReceiveWithAnyArgs().LogErrorAsync(default!, default);
        await using var verify = Fixture.CreateContext();
        var reviewMarkers = await verify.StockLedgerEntries
            .Where(e => e.EventType == StockEventType.ReservationReviewRequired)
            .CountAsync();
        reviewMarkers.ShouldBe(101);
        inventory.ReservedQuantity.Value.ShouldBe(0);
    }

    [SkippableFact]
    public async Task ExecuteAsync_WithOnlyFreshReservations_DoesNotRelease()
    {
        await SeedExpiredReservationAsync("ORDER-FRESH", FixedNow.AddMinutes(-5));
        var job = BuildJob(expiryMinutes: 30);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await job.StartAsync(cts.Token); }        catch (OperationCanceledException) { }
        if (job.ExecuteTask is not null)
        {
            try { await job.ExecuteTask.WaitAsync(TimeSpan.FromSeconds(30)); }
            catch (Exception ex) when (ex is OperationCanceledException || ex is TimeoutException) { }
        }
        await job.StopAsync(CancellationToken.None);

        await _inventoryService.DidNotReceiveWithAnyArgs().RollbackReservationsAsync(default!, default);
        await _inventoryService.DidNotReceiveWithAnyArgs().ReleaseReservationAsync(default!, default!, default!, default!, default);
    }

    [SkippableFact]
    public async Task ExecuteAsync_AcquiresLockWithExpectedKeyAndExpiry()
    {
        var job = BuildJob();

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try { await job.StartAsync(cts.Token); }        catch (OperationCanceledException) { }
        if (job.ExecuteTask is not null)
        {
            try { await job.ExecuteTask.WaitAsync(TimeSpan.FromSeconds(30)); }
            catch (Exception ex) when (ex is OperationCanceledException || ex is TimeoutException) { }
        }
        await job.StopAsync(CancellationToken.None);

        await _distributedLock.Received().AcquireAsync(
            "jobs:inventory-reservation-expiry",
            TimeSpan.FromMinutes(10),
            Arg.Any<CancellationToken>());
    }
}


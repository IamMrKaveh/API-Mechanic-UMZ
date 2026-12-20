using Application.Inventory.Contracts;
using Domain.Inventory.Enums;
using Domain.Inventory.ValueObjects;
using Domain.Variant.ValueObjects;
using Infrastructure.Inventory.Repositories;
using Infrastructure.Inventory.Services;
using Infrastructure.Order.Repositories;
using Infrastructure.Persistence;

namespace Tests.Integration.Inventory;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class InventoryRollbackIntegrationTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private static readonly DateTime FixedNow = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    [SkippableFact]
    public async Task RollbackReservations_WhenReferenceHasTwoVariants_ReleasesBothAndPersistsReleaseLedger()
    {
        var firstVariantId = await SeedVariantWithStockAsync(initialStock: 10);
        var secondVariantId = await SeedVariantWithStockAsync(initialStock: 10);
        DateTimeProvider.UtcNow.Returns(FixedNow);
        var referenceNumber = $"ORDER-{Guid.NewGuid():N}";

        await using (var reserveContext = Fixture.CreateContext())
        {
            var service = CreateService(reserveContext);
            (await service.ReserveStockAsync(
                firstVariantId, StockQuantity.Create(4), referenceNumber)).ShouldBeSuccess();
            (await service.ReserveStockAsync(
                secondVariantId, StockQuantity.Create(3), referenceNumber)).ShouldBeSuccess();
        }

        await using (var rollbackContext = Fixture.CreateContext())
        {
            var result = await CreateService(rollbackContext)
                .RollbackReservationsAsync(referenceNumber, CancellationToken.None);

            result.ShouldBeSuccess();
        }

        await using var verify = Fixture.CreateContext();
        var inventories = await verify.Inventories
            .Include(inventory => inventory.LedgerEntries)
            .Where(inventory => inventory.VariantId == firstVariantId || inventory.VariantId == secondVariantId)
            .ToListAsync();

        inventories.Count.ShouldBe(2);
        inventories.ShouldAllBe(inventory => inventory.ReservedQuantity.Value == 0);
        inventories.ShouldAllBe(inventory => inventory.AvailableQuantity == 10);
        inventories
            .SelectMany(inventory => inventory.LedgerEntries)
            .Count(entry => entry.ReferenceNumber == referenceNumber
                && entry.EventType == StockEventType.ReservationRelease)
            .ShouldBe(2);
    }

    private InventoryService CreateService(DBContext context) =>
        new(
            new InventoryRepository(context),
            new OrderRepository(context),
            new UnitOfWork(context, new PostCommitActions(), Substitute.For<ILogger<UnitOfWork>>()),
            AuditService,
            DateTimeProvider);

    private async Task<VariantId> SeedVariantWithStockAsync(int initialStock)
    {
        var (_, category) = await SeedBrandWithCategoryAsync();
        var brand = Context.Brands.First();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Rollback Product {suffix}")
            .WithSlug($"rollback-product-{suffix}")
            .WithBrandId(brand.Id)
            .WithCategoryId(category.Id)
            .Build();
        product.ClearDomainEvents();
        Context.Products.Add(product);
        await Context.SaveChangesAsync();

        var variant = new ProductVariantBuilder()
            .WithProductId(product.Id)
            .WithSku($"SKU-{Guid.NewGuid():N}"[..20])
            .WithSellingPrice(100_000m)
            .Build();
        variant.ClearDomainEvents();
        Context.ProductVariants.Add(variant);
        await Context.SaveChangesAsync();

        var inventory = new InventoryBuilder()
            .WithVariantId(variant.Id)
            .WithInitialStock(initialStock)
            .Build();
        inventory.ClearDomainEvents();
        Context.Inventories.Add(inventory);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        return variant.Id;
    }
}

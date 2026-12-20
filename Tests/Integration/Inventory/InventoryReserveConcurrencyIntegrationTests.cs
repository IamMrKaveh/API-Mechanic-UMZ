using Application.Inventory.Contracts;
using Domain.Inventory.ValueObjects;
using Domain.Order.ValueObjects;
using Domain.Variant.ValueObjects;
using Infrastructure.Inventory.Repositories;
using Infrastructure.Inventory.Services;
using Infrastructure.Order.Repositories;
using Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using SharedKernel.Results;

namespace Tests.Integration.Inventory;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class InventoryReserveConcurrencyIntegrationTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private static readonly DateTime FixedNow = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    [SkippableFact]
    public async Task ReserveStock_WhenTwoOrdersRaceForSameVariant_OnlyOneSucceedsAndStockNeverNegative()
    {
        var variantId = await SeedVariantWithStockAsync(initialStock: 10);
        DateTimeProvider.UtcNow.Returns(FixedNow);

        await using var firstContext = Fixture.CreateContext();
        await using var secondContext = Fixture.CreateContext();
        await firstContext.Inventories.SingleAsync(item => item.VariantId == variantId);
        await secondContext.Inventories.SingleAsync(item => item.VariantId == variantId);
        var ready = 0;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<ServiceResult> ReserveAsync(DBContext context, string referenceNumber)
        {
            var service = new InventoryService(
                new InventoryRepository(context),
                new OrderRepository(context),
                new UnitOfWork(context, new PostCommitActions(), Substitute.For<ILogger<UnitOfWork>>()),
                AuditService,
                DateTimeProvider);

            if (Interlocked.Increment(ref ready) == 2)
                start.SetResult();
            await start.Task;

            return await service.ReserveStockForOrderAsync(
                [new StockReservationRequest(variantId, StockQuantity.Create(7), null)],
                referenceNumber,
                CancellationToken.None);
        }

        var outcomes = await Task.WhenAll(
            ReserveAsync(firstContext, $"ORDER-{Guid.NewGuid()}"),
            ReserveAsync(secondContext, $"ORDER-{Guid.NewGuid()}"));

        outcomes.Count(result => result.IsSuccess).ShouldBe(1);

        await using var verify = Fixture.CreateContext();
        var persisted = await verify.Inventories.SingleAsync(item => item.VariantId == variantId);
        persisted.ReservedQuantity.Value.ShouldBe(7);
        persisted.AvailableQuantity.ShouldBe(3);
        persisted.AvailableQuantity.ShouldBeGreaterThanOrEqualTo(0);
    }

    private async Task<VariantId> SeedVariantWithStockAsync(int initialStock)
    {
        var (_, category) = await SeedBrandWithCategoryAsync();
        var brand = Context.Brands.First();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Concurrency Product {suffix}")
            .WithSlug($"concurrency-product-{suffix}")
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

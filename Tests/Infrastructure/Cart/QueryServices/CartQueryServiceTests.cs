using Application.Cart.Contracts;
using Application.Media.Contracts;
using Application.Media.Features.Shared;
using Domain.Product.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;
using Infrastructure.Cart.QueryServices;
using Infrastructure.Inventory.Repositories;
using Infrastructure.Variant.Repositories;
using Tests.TestInfrastructure.Helpers;
using Carts = Domain.Cart.Aggregates.Cart;

namespace Tests.Infrastructure.Cart.QueryServices;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public class CartQueryServiceTests(PostgresContainerFixture fixture) : IAsyncLifetime
{
    private readonly PostgresContainerFixture _fixture = fixture;
    private DBContext _context = null!;
    private IMediaQueryService _mediaService = null!;
    private ICartQueryService _sut = null!;

    public Task InitializeAsync()
    {
        Skip.IfNot(_fixture.IsDockerAvailable, _fixture.UnavailabilityReason ?? "Docker engine not available.");

        _context = _fixture.CreateContext();
        _mediaService = Substitute.For<IMediaQueryService>();
        _mediaService.GetPrimaryByEntitiesAsync(
                Arg.Any<string>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, MediaDto>());

        // The validation reads availability and current price from the same
        // repositories the checkout command uses, so they must be backed by
        // the seeded database context rather than substitutes.
        _sut = new CartQueryService(
            _context,
            _mediaService,
            new InventoryRepository(_context),
            new VariantRepository(_context));
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (!_fixture.IsDockerAvailable)
            return;

        await _context.DisposeAsync();
        await _fixture.ResetAsync();
    }

    private async Task<UserId> SeedUserAsync()
    {
        var rawHex = Guid.NewGuid().ToString("N");
        var lettersOnly = new string(rawHex.Where(char.IsLetter).ToArray());
        var suffix = lettersOnly.Length >= 8 ? lettersOnly[..8] : lettersOnly.PadRight(8, 'a');

        var user = new UserBuilder()
            .WithFullName(FullName.Create($"First{suffix}", $"Last{suffix}"))
            .WithEmail($"user-{rawHex[..8]}@example.com")
            .Build();

        user.ClearDomainEvents();
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        return user.Id;
    }

    private static Carts CreateUserCartWithItems(
        UserId userId,
        params (VariantId variantId, ProductId productId, string productName, string sku, decimal unitPrice, decimal originalPrice, int quantity)[] items)
    {
        var cart = Carts.CreateForUser(userId, TestClock.UtcNow);
        foreach (var item in items)
        {
            cart.AddItem(
                item.variantId,
                item.productId,
                ProductName.Create(item.productName),
                Sku.Create(item.sku),
                Money.Create(item.unitPrice, "IRT"),
                Money.Create(item.originalPrice, "IRT"),
                item.quantity, TestClock.UtcNow);
        }
        return cart;
    }

    [SkippableFact]
    public async Task GetCartDetailAsync_NoUserNoGuestToken_ReturnsNull()
    {
        var result = await _sut.GetCartDetailAsync(userId: null, guestToken: null);

        result.ShouldBeNull();
    }

    [SkippableFact]
    public async Task GetCartDetailAsync_UserWithoutCart_ReturnsNull()
    {
        var result = await _sut.GetCartDetailAsync(userId: UserId.NewId(), guestToken: null);

        result.ShouldBeNull();
    }

    [SkippableFact]
    public async Task GetCartDetailAsync_UserWithCart_ReturnsMappedCart()
    {
        var userId = await SeedUserAsync();
        var variantId = VariantId.NewId();
        var productId = ProductId.NewId();

        var cart = CreateUserCartWithItems(userId,
            (variantId, productId, "Test Product", "SKU-100", 100_000m, 120_000m, 2));

        _context.Carts.Add(cart);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _sut.GetCartDetailAsync(userId, guestToken: null);

        result.ShouldNotBeNull();
        result!.UserId.ShouldBe(userId.Value);
        result.GuestToken.ShouldBeNull();
        result.Items.Count.ShouldBe(1);
        result.Items[0].VariantId.ShouldBe(variantId.Value);
        result.Items[0].ProductId.ShouldBe(productId.Value);
        result.Items[0].ProductName.ShouldBe("Test Product");
        result.Items[0].VariantSku.ShouldBe("SKU-100");
        result.Items[0].Quantity.ShouldBe(2);
        result.Items[0].UnitPrice.ShouldBe(100_000m);
        result.Items[0].TotalPrice.ShouldBe(200_000m);
        result.TotalPrice.ShouldBe(200_000m);
        result.TotalItems.ShouldBe(2);
    }

    [SkippableFact]
    public async Task GetCartDetailAsync_CartWithMultipleItems_SumsCorrectly()
    {
        var userId = await SeedUserAsync();
        var cart = CreateUserCartWithItems(userId,
            (VariantId.NewId(), ProductId.NewId(), "Product A", "SKU-A", 50_000m, 60_000m, 3),
            (VariantId.NewId(), ProductId.NewId(), "Product B", "SKU-B", 200_000m, 220_000m, 1));

        _context.Carts.Add(cart);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _sut.GetCartDetailAsync(userId, guestToken: null);

        result.ShouldNotBeNull();
        result!.Items.Count.ShouldBe(2);
        result.TotalItems.ShouldBe(4);
        result.TotalPrice.ShouldBe(3 * 50_000m + 1 * 200_000m);
    }

    [SkippableFact]
    public async Task GetCartDetailAsync_UserProvided_DoesNotReturnCheckedOutCart()
    {
        var userId = await SeedUserAsync();
        var cart = CreateUserCartWithItems(userId,
            (VariantId.NewId(), ProductId.NewId(), "Item", "SKU-X", 100m, 100m, 1));

        typeof(Carts)
            .GetProperty(nameof(Carts.IsCheckedOut))!
            .SetValue(cart, true);

        _context.Carts.Add(cart);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _sut.GetCartDetailAsync(userId, guestToken: null);

        result.ShouldBeNull();
    }

    [SkippableFact]
    public async Task GetCartSummaryAsync_UserWithCart_ReturnsAggregatedSummary()
    {
        var userId = await SeedUserAsync();
        var cart = CreateUserCartWithItems(userId,
            (VariantId.NewId(), ProductId.NewId(), "AA", "SKU-1", 100m, 100m, 2),
            (VariantId.NewId(), ProductId.NewId(), "BB", "SKU-2", 300m, 300m, 5));

        _context.Carts.Add(cart);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _sut.GetCartSummaryAsync(userId, guestToken: null);

        result.ShouldNotBeNull();
        result.ItemCount.ShouldBe(2);
        result.TotalQuantity.ShouldBe(7);
        result.TotalPrice.ShouldBe(2 * 100m + 5 * 300m);
    }

    [SkippableFact]
    public async Task ValidateCartForCheckoutAsync_UserWithEmptyCart_ReturnsCartEmptyError()
    {
        var userId = await SeedUserAsync();
        var cart = Carts.CreateForUser(userId, TestClock.UtcNow);
        _context.Carts.Add(cart);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _sut.ValidateCartForCheckoutAsync(userId, guestToken: null);

        result.IsValid.ShouldBeFalse();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].ShouldContain("خالی");
    }

    [SkippableFact]
    public async Task ValidateCartForCheckoutAsync_UserWithNonEmptyCart_ReportsMissingInventory()
    {
        var userId = await SeedUserAsync();
        var cart = CreateUserCartWithItems(userId,
            (VariantId.NewId(), ProductId.NewId(), "Product", "SKU-Z", 500m, 500m, 1));

        _context.Carts.Add(cart);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _sut.ValidateCartForCheckoutAsync(userId, guestToken: null);

        // The variant has no inventory row at all, so checkout must not report
        // the cart as ready: the stock issue is surfaced before order creation.
        result.IsValid.ShouldBeFalse();
        result.StockIssues.Count.ShouldBe(1);
        result.StockIssues[0].AvailableStock.ShouldBe(0);
        result.Errors.Count.ShouldBe(0);
    }

    [SkippableFact]
    public async Task ValidateCartForCheckoutAsync_WhenStockIsShort_ReportsIssueWithAvailableQuantity()
    {
        var userId = await SeedUserAsync();
        var (_, _, product) = await CatalogSeeder.SeedProductAsync(_context);
        var variantId = VariantId.NewId();
        var cart = CreateUserCartWithItems(userId,
            (variantId, product.Id, "Scarce", "SKU-S", 100m, 100m, 5));

        _context.Carts.Add(cart);

        var variant = new ProductVariantBuilder()
            .WithId(variantId)
            .WithProductId(product.Id)
            .WithSellingPrice(100m)
            .Build();
        variant.ClearDomainEvents();
        _context.ProductVariants.Add(variant);

        var inventory = new InventoryBuilder().WithVariantId(variantId).WithInitialStock(2).Build();
        _context.Inventories.Add(inventory);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _sut.ValidateCartForCheckoutAsync(userId, guestToken: null);

        result.IsValid.ShouldBeFalse();
        result.StockIssues.Count.ShouldBe(1);
        result.StockIssues[0].VariantId.ShouldBe(variantId.Value);
        result.StockIssues[0].RequestedQuantity.ShouldBe(5);
        result.StockIssues[0].AvailableStock.ShouldBe(2);
    }

    [SkippableFact]
    public async Task ValidateCartForCheckoutAsync_WhenUnlimitedStockProvided_NoStockIssue()
    {
        var userId = await SeedUserAsync();
        var (_, _, product) = await CatalogSeeder.SeedProductAsync(_context);
        var variantId = VariantId.NewId();
        var cart = CreateUserCartWithItems(userId,
            (variantId, product.Id, "Endless", "SKU-E", 100m, 100m, 999));

        _context.Carts.Add(cart);

        var variant = new ProductVariantBuilder()
            .WithId(variantId)
            .WithProductId(product.Id)
            .WithSellingPrice(100m)
            .Build();
        variant.ClearDomainEvents();
        _context.ProductVariants.Add(variant);

        var inventory = new InventoryBuilder().WithVariantId(variantId).AsUnlimited().Build();
        _context.Inventories.Add(inventory);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _sut.ValidateCartForCheckoutAsync(userId, guestToken: null);

        result.StockIssues.Count.ShouldBe(0);
    }

    [SkippableFact]
    public async Task ValidateCartForCheckoutAsync_WhenVariantPriceIncreased_ReportsPriceChange()
    {
        var userId = await SeedUserAsync();
        var (_, _, product) = await CatalogSeeder.SeedProductAsync(_context);
        var variantId = VariantId.NewId();
        // The cart stores the old unit price (100) while the variant now sells at 150.
        var cart = CreateUserCartWithItems(userId,
            (variantId, product.Id, "ChangedPrice", "SKU-P", 100m, 100m, 1));

        _context.Carts.Add(cart);

        var inventory = new InventoryBuilder().WithVariantId(variantId).WithInitialStock(5).Build();
        _context.Inventories.Add(inventory);

        // Stock is fine, so the only blocker is the drifted price.
        var variant = new ProductVariantBuilder()
            .WithId(variantId)
            .WithProductId(product.Id)
            .WithSellingPrice(150m)
            .Build();
        variant.ClearDomainEvents();
        _context.ProductVariants.Add(variant);

        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _sut.ValidateCartForCheckoutAsync(userId, guestToken: null);

        result.IsValid.ShouldBeFalse();
        result.StockIssues.Count.ShouldBe(0);
        result.PriceChanges.Count.ShouldBe(1);
        result.PriceChanges[0].VariantId.ShouldBe(variantId.Value);
        result.PriceChanges[0].ProductName.ShouldBe("ChangedPrice");
        result.PriceChanges[0].OldPrice.ShouldBe(100m);
        result.PriceChanges[0].NewPrice.ShouldBe(150m);
    }

    [SkippableFact]
    public async Task ValidateCartForCheckoutAsync_WithStockAndMatchingPrice_ReturnsHealthyCart()
    {
        var userId = await SeedUserAsync();
        var (_, _, product) = await CatalogSeeder.SeedProductAsync(_context);
        var variantId = VariantId.NewId();
        var cart = CreateUserCartWithItems(userId,
            (variantId, product.Id, "Healthy", "SKU-H", 100m, 100m, 2));

        _context.Carts.Add(cart);

        var inventory = new InventoryBuilder().WithVariantId(variantId).WithInitialStock(10).Build();
        _context.Inventories.Add(inventory);

        // Current selling price equals the stored unit price, so nothing blocks.
        var variant = new ProductVariantBuilder()
            .WithId(variantId)
            .WithProductId(product.Id)
            .WithSellingPrice(100m)
            .Build();
        variant.ClearDomainEvents();
        _context.ProductVariants.Add(variant);

        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _sut.ValidateCartForCheckoutAsync(userId, guestToken: null);

        result.IsValid.ShouldBeTrue();
        result.StockIssues.ShouldBeEmpty();
        result.PriceChanges.ShouldBeEmpty();
        result.Errors.ShouldBeEmpty();
    }
}


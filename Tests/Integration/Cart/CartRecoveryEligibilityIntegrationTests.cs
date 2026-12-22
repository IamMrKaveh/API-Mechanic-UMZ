using Domain.Cart.Aggregates;
using Domain.Cart.ValueObjects;
using Domain.Product.ValueObjects;
using Domain.Variant.ValueObjects;
using Infrastructure.Cart.Repositories;
using SharedKernel.ValueObjects;
using CartAggregate = Domain.Cart.Aggregates.Cart;
using UserId = Domain.User.ValueObjects.UserId;

namespace Tests.Integration.Cart;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class CartRecoveryEligibilityIntegrationTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private static readonly DateTime Now = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    [SkippableFact]
    public async Task GetEligibleCarts_ReturnsOnlyAbandonedCartsWithinCap()
    {
        var eligibleUser = await SeedUserAsync();
        var recentJourneyUser = await SeedUserAsync();
        var eligibleCart = await SeedCartAsync(eligibleUser.Id, Now.AddHours(-2));
        var recentCart = await SeedCartAsync(recentJourneyUser.Id, Now.AddHours(-2));

        Context.CartRecoveryJourneys.Add(
            CartRecoveryJourney.Create(recentCart.Id, recentJourneyUser.Id, Now.AddDays(-1)));
        await Context.SaveChangesAsync();

        var repository = new CartRecoveryJourneyRepository(Context);
        var result = await repository.GetEligibleCartsAsync(
            Now.AddMinutes(-60), Now.AddDays(-7), 1, 200);

        result.TotalCount.ShouldBe(1);
        result.Items.Single().CartId.ShouldBe(eligibleCart.Id);
        result.Items.Single().UserId.ShouldBe(eligibleUser.Id);
    }

    private async Task<CartAggregate> SeedCartAsync(
        UserId userId,
        DateTime lastActivity)
    {
        var cart = CartAggregate.CreateForUser(userId, lastActivity);
        cart.AddItem(
            VariantId.NewId(),
            ProductId.NewId(),
            ProductName.Create("کالا"),
            Sku.Create($"SKU-{Guid.NewGuid():N}"[..20]),
            Money.Create(100_000m),
            Money.Create(120_000m),
            1,
            lastActivity);
        cart.ClearDomainEvents();
        Context.Carts.Add(cart);
        await Context.SaveChangesAsync();
        return cart;
    }
}

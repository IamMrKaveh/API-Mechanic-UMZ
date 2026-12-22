using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Cart;

[Collection(nameof(DatabaseCollection))]
public sealed class GuestCartMergeEndToEndTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private MechanicWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _factory = new MechanicWebApplicationFactory(Fixture);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });
    }

    protected override Task OnDisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [SkippableFact]
    public async Task MergeCart_GuestCartExistsAndUserHasNoCart_AssignsGuestCartToUser()
    {
        var variantId = await SeedVariantAsync();
        var guestToken = Guid.NewGuid().ToString();

        var addResponse = await AddGuestItemAsync(variantId, guestToken, quantity: 2);
        addResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121510001");

        using var mergeRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/cart/merge",
            login.AccessToken);
        mergeRequest.Headers.Add("X-Guest-Token", guestToken);
        var mergeResponse = await _client.SendAsync(mergeRequest);

        mergeResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var userCartCount = await Context.Carts.CountAsync(
            c => c.UserId == UserId.From(login.UserId));
        userCartCount.ShouldBe(1);

        var totalCartCount = await Context.Carts.CountAsync();
        totalCartCount.ShouldBe(1);

        var cartQuantity = await ReadUserCartQuantityAsync(login.AccessToken, variantId);
        cartQuantity.ShouldBe(2);
    }

    [SkippableFact]
    public async Task MergeCart_GuestAndUserCartsHaveSameVariant_SumsQuantities()
    {
        var variantId = await SeedVariantAsync();
        var guestToken = Guid.NewGuid().ToString();
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121510002");

        using var userAddRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/cart/items",
            login.AccessToken,
            body: new { variantId, quantity = 1 });
        var userAddResponse = await _client.SendAsync(userAddRequest);
        userAddResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var guestAddResponse = await AddGuestItemAsync(variantId, guestToken, quantity: 2);
        guestAddResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var mergeRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/cart/merge",
            login.AccessToken);
        mergeRequest.Headers.Add("X-Guest-Token", guestToken);
        var mergeResponse = await _client.SendAsync(mergeRequest);

        mergeResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var cartQuantity = await ReadUserCartQuantityAsync(login.AccessToken, variantId);
        cartQuantity.ShouldBe(3);

        Context.ChangeTracker.Clear();
        var totalCartCount = await Context.Carts.CountAsync();
        totalCartCount.ShouldBe(1);
    }

    [SkippableFact]
    public async Task MergeCart_WithoutGuestTokenHeader_LeavesUserCartUnchanged()
    {
        var variantId = await SeedVariantAsync();
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121510003");

        using var userAddRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/cart/items",
            login.AccessToken,
            body: new { variantId, quantity = 1 });
        var userAddResponse = await _client.SendAsync(userAddRequest);
        userAddResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var mergeRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/cart/merge",
            login.AccessToken);
        var mergeResponse = await _client.SendAsync(mergeRequest);

        mergeResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var cartQuantity = await ReadUserCartQuantityAsync(login.AccessToken, variantId);
        cartQuantity.ShouldBe(1);
    }

    private async Task<HttpResponseMessage> AddGuestItemAsync(Guid variantId, string guestToken, int quantity)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/cart/items");
        request.Headers.Add("X-Guest-Token", guestToken);
        request.Content = JsonContent.Create(new { variantId, quantity });
        return await _client.SendAsync(request);
    }

    private async Task<int> ReadUserCartQuantityAsync(string accessToken, Guid variantId)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            "/api/v1/cart",
            accessToken);
        var response = await _client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = document.RootElement.GetProperty("data").GetProperty("items");
        var item = items.EnumerateArray().Single(i => i.GetProperty("variantId").GetGuid() == variantId);
        return item.GetProperty("quantity").GetInt32();
    }

    private async Task<Guid> SeedVariantAsync()
    {
        var (brand, category) = await SeedBrandWithCategoryAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Merge Product {suffix}")
            .WithSlug($"merge-product-{suffix}")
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
            .WithInitialStock(20)
            .Build();
        inventory.ClearDomainEvents();
        Context.Inventories.Add(inventory);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        return variant.Id.Value;
    }
}

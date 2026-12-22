using System.Net;
using System.Text.Json;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Payment;

[Collection(nameof(DatabaseCollection))]
public sealed class DuplicatePaymentCallbackEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task VerifyPayment_SameAuthorityTwice_SinglePaidTransitionAndSingleGatewayVerification()
    {
        var (variantId, shippingId) = await SeedCatalogAsync();
        var phone = "09121620001";
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, phone);

        var addressId = await CreateAddressAsync(login, phone);
        await AddCartItemAsync(login, variantId);
        var cartId = await GetCartIdAsync(login);

        var orderId = await CreateOrderAsync(login, cartId, shippingId, addressId);

        var firstVerify = await _client.GetAsync("/api/v1/payments/verify?authority=FAKE-AUTHORITY-1&status=OK");
        firstVerify.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var orderAfterFirst = await Context.Orders.FirstAsync(o => o.Id == OrderId.From(orderId));
        orderAfterFirst.Status.ToString().ShouldContain("Paid");

        var secondVerify = await _client.GetAsync("/api/v1/payments/verify?authority=FAKE-AUTHORITY-1&status=OK");
        secondVerify.StatusCode.ShouldBe(HttpStatusCode.OK);

        _factory.PaymentGateway.VerifyCalls.Count.ShouldBe(1);

        Context.ChangeTracker.Clear();
        var orderAfterSecond = await Context.Orders.FirstAsync(o => o.Id == OrderId.From(orderId));
        orderAfterSecond.Status.ToString().ShouldContain("Paid");

        var transactionCount = await Context.PaymentTransactions.CountAsync(
            t => t.OrderId == OrderId.From(orderId));
        transactionCount.ShouldBe(1);
    }

    private async Task<(Guid VariantId, Guid ShippingId)> SeedCatalogAsync()
    {
        var (brand, category) = await SeedBrandWithCategoryAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Duplicate Callback Product {suffix}")
            .WithSlug($"duplicate-callback-product-{suffix}")
            .WithBrandId(brand.Id)
            .WithCategoryId(category.Id)
            .Build();
        product.ClearDomainEvents();
        Context.Products.Add(product);
        await Context.SaveChangesAsync();

        var variant = new ProductVariantBuilder()
            .WithProductId(product.Id)
            .WithSku($"SKU-{Guid.NewGuid():N}"[..20])
            .WithSellingPrice(200_000m)
            .Build();
        variant.ClearDomainEvents();
        Context.ProductVariants.Add(variant);
        await Context.SaveChangesAsync();

        var inventory = new InventoryBuilder()
            .WithVariantId(variant.Id)
            .WithInitialStock(10)
            .Build();
        inventory.ClearDomainEvents();
        Context.Inventories.Add(inventory);
        await Context.SaveChangesAsync();

        var shipping = new ShippingBuilder()
            .WithName("Standard")
            .WithBaseCost(50_000m, "IRT")
            .AsDefault()
            .ClearEventsAfterBuild()
            .Build();
        Context.Shippings.Add(shipping);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        return (variant.Id.Value, shipping.Id.Value);
    }

    private async Task<Guid> CreateAddressAsync(FactoryLoginResult login, string phone)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/profile/addresses",
            login.AccessToken,
            body: new
            {
                title = "Home",
                receiverName = "Test User",
                phoneNumber = phone,
                province = "Tehran",
                city = "Tehran",
                address = "Street 1",
                postalCode = "1234567890",
            });
        var response = await _client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadDataGuidAsync(response, "id");
    }

    private async Task AddCartItemAsync(FactoryLoginResult login, Guid variantId)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/cart/items",
            login.AccessToken,
            body: new { variantId, quantity = 1 });
        var response = await _client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<Guid> GetCartIdAsync(FactoryLoginResult login)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            "/api/v1/cart",
            login.AccessToken);
        var response = await _client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadDataGuidAsync(response, "id");
    }

    private async Task<Guid> CreateOrderAsync(
        FactoryLoginResult login,
        Guid cartId,
        Guid shippingId,
        Guid addressId)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/orders",
            login.AccessToken,
            body: new
            {
                cartId,
                shippingId,
                addressId,
                paymentGateway = "ZarinPal",
                idempotencyKey = Guid.NewGuid(),
            });
        var response = await _client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await ReadDataGuidAsync(response, "orderId");
    }

    private static async Task<Guid> ReadDataGuidAsync(HttpResponseMessage response, string propertyName)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("data").GetProperty(propertyName).GetGuid();
    }
}

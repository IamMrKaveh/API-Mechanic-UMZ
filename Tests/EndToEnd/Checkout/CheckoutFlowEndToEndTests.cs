using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;
using SharedKernel.Exceptions;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Checkout;

[Collection(nameof(DatabaseCollection))]
public sealed class CheckoutFlowEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task GetAvailableShippings_IncludesSeededShippingWithExpectedCost()
    {
        var (_, shippingId) = await SeedCatalogAsync();
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121310001");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            "/api/v1/checkout/shipping/available?orderAmount=200000",
            login.AccessToken);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var options = document.RootElement.GetProperty("data").EnumerateArray().ToList();
        var seeded = options.SingleOrDefault(o => o.GetProperty("id").GetGuid() == shippingId);
        seeded.ValueKind.ShouldNotBe(JsonValueKind.Undefined);
        seeded.GetProperty("cost").GetDecimal().ShouldBe(50_000m);
    }

    [SkippableFact]
    public async Task Checkout_SameIdempotencyKeyTwice_CreatesSingleOrder()
    {
        var (variantId, shippingId) = await SeedCatalogAsync();
        var prepared = await PrepareCheckoutAsync("09121310002", variantId);
        var idempotencyKey = Guid.NewGuid();

        var first = await PostCheckoutAsync(prepared, shippingId, idempotencyKey);
        var second = await PostCheckoutAsync(prepared, shippingId, idempotencyKey);

        first.OrderId.ShouldNotBe(Guid.Empty);
        second.OrderId.ShouldBe(first.OrderId);

        Context.ChangeTracker.Clear();
        var orderCount = await Context.Orders.CountAsync(o => o.UserId == UserId.From(prepared.Login.UserId));
        orderCount.ShouldBe(1);
    }

    [SkippableFact]
    public async Task Checkout_DifferentIdempotencyKeys_CreatesTwoOrders()
    {
        var (variantId, shippingId) = await SeedCatalogAsync();
        var firstPrepared = await PrepareCheckoutAsync("09121310005", variantId);
        var first = await PostCheckoutAsync(firstPrepared, shippingId, Guid.NewGuid());

        var secondPrepared = await PrepareCheckoutAsync("09121310005", variantId);
        var second = await PostCheckoutAsync(secondPrepared, shippingId, Guid.NewGuid());

        second.OrderId.ShouldNotBe(first.OrderId);

        Context.ChangeTracker.Clear();
        var orderCount = await Context.Orders.CountAsync(o => o.UserId == UserId.From(firstPrepared.Login.UserId));
        orderCount.ShouldBe(2);
    }

    [SkippableFact]
    public async Task Checkout_EmptyIdempotencyKey_ReturnsBadRequest()
    {
        var (variantId, shippingId) = await SeedCatalogAsync();
        var prepared = await PrepareCheckoutAsync("09121310006", variantId);

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/orders",
            prepared.Login.AccessToken,
            body: new
            {
                cartId = prepared.CartId,
                shippingId,
                addressId = prepared.AddressId,
                discountCode = (string?)null,
                paymentGateway = "ZarinPal",
                idempotencyKey = Guid.Empty,
            });
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task Checkout_WithDiscountCode_AppliesDiscountToOrder()
    {
        var (variantId, shippingId) = await SeedCatalogAsync();
        var discount = new DiscountCodeBuilder()
            .WithCode("SAVE10")
            .WithStartsAt(TestClock.UtcNow.AddDays(-1))
            .WithExpiresAt(TestClock.UtcNow.AddDays(1))
            .Build();
        discount.ClearDomainEvents();
        Context.DiscountCodes.Add(discount);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var prepared = await PrepareCheckoutAsync("09121310003", variantId);
        var idempotencyKey = Guid.NewGuid();

        var checkout = await PostCheckoutAsync(prepared, shippingId, idempotencyKey, discountCode: "SAVE10");

        Context.ChangeTracker.Clear();
        var order = await Context.Orders.FirstAsync(o => o.Id == OrderId.From(checkout.OrderId));
        order.DiscountAmount.Amount.ShouldBeGreaterThan(0m);
    }

    [SkippableFact]
    public async Task PaymentVerify_WithFakeGatewaySuccess_MarksOrderPaid()
    {
        var (variantId, shippingId) = await SeedCatalogAsync();
        var prepared = await PrepareCheckoutAsync("09121310004", variantId);

        var checkout = await PostCheckoutAsync(prepared, shippingId, Guid.NewGuid());

        var verifyResponse = await _client.GetAsync(
            "/api/v1/payments/verify?authority=FAKE-AUTHORITY-1&status=OK");

        verifyResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        _factory.PaymentGateway.VerifyCalls.Count.ShouldBe(1);

        Context.ChangeTracker.Clear();
        var order = await Context.Orders.FirstAsync(o => o.Id == OrderId.From(checkout.OrderId));
        order.Status.ToString().ShouldContain("Paid");
    }

    [SkippableFact]
    public async Task Checkout_WhenGatewayInitiateFails_CompensatesOrderAndRollsBackReservation()
    {
        var (variantId, shippingId) = await SeedCatalogAsync();
        _factory.PaymentGatewaySandbox.InitiateException =
            new PermanentGatewayException("Zarinpal", "gateway down", "-99");
        _factory.PaymentGateway.InitiateException =
            new PermanentGatewayException("Zarinpal", "gateway down", "-99");
        var prepared = await PrepareCheckoutAsync("09121310005", variantId);

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/orders",
            prepared.Login.AccessToken,
            body: new
            {
                cartId = prepared.CartId,
                shippingId,
                addressId = prepared.AddressId,
                paymentGateway = "ZarinPal",
                idempotencyKey = Guid.NewGuid(),
            });
        var response = await _client.SendAsync(request);

        ((int)response.StatusCode).ShouldNotBe(201);

        Context.ChangeTracker.Clear();
        var order = await Context.Orders.FirstAsync(o => o.UserId == UserId.From(prepared.Login.UserId));
        order.Status.ToString().ShouldContain("Cancelled");

        var inventory = await Context.Inventories.FirstAsync(i => i.VariantId == VariantId.From(variantId));
        inventory.ReservedQuantity.Value.ShouldBe(0);
    }

    private sealed record PreparedCheckout(
        FactoryLoginResult Login,
        Guid CartId,
        Guid AddressId);

    private sealed record CheckoutResult(Guid OrderId);

    private async Task<(Guid VariantId, Guid ShippingId)> SeedCatalogAsync()
    {
        var (brand, category) = await SeedBrandWithCategoryAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Checkout Product {suffix}")
            .WithSlug($"checkout-product-{suffix}")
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

    private async Task<PreparedCheckout> PrepareCheckoutAsync(string phone, Guid variantId)
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, phone);

        using var addressRequest = FactoryAuthHelper.CreateAuthedRequest(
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
        var addressResponse = await _client.SendAsync(addressRequest);
        addressResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var addressId = await ReadDataGuidAsync(addressResponse, "id");

        using var cartRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/cart/items",
            login.AccessToken,
            body: new { variantId, quantity = 1 });
        var cartResponse = await _client.SendAsync(cartRequest);
        cartResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var getCartRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            "/api/v1/cart",
            login.AccessToken);
        var getCartResponse = await _client.SendAsync(getCartRequest);
        getCartResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cartId = await ReadDataGuidAsync(getCartResponse, "id");

        return new PreparedCheckout(login, cartId, addressId);
    }

    private async Task<CheckoutResult> PostCheckoutAsync(
        PreparedCheckout prepared,
        Guid shippingId,
        Guid idempotencyKey,
        string? discountCode = null)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/orders",
            prepared.Login.AccessToken,
            body: new
            {
                cartId = prepared.CartId,
                shippingId,
                addressId = prepared.AddressId,
                discountCode,
                paymentGateway = "ZarinPal",
                idempotencyKey,
            });
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var orderId = await ReadDataGuidAsync(response, "orderId");
        return new CheckoutResult(orderId);
    }

    private static async Task<Guid> ReadDataGuidAsync(HttpResponseMessage response, string propertyName)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("data").GetProperty(propertyName).GetGuid();
    }
}

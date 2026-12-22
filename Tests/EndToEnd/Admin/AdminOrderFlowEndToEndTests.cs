using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Domain.Order.ValueObjects;
using Domain.Payment.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Admin;

[Collection(nameof(DatabaseCollection))]
public sealed class AdminOrderFlowEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task UpdateStatus_ValidTransitionCreatedToPending_Returns200()
    {
        var orderId = await SeedOrderAsync();
        var admin = await LoginAsAdminAsync("09121410001");

        var rowVersion = await GetRowVersionAsync(admin.AccessToken, orderId);
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Patch,
            $"/api/v1/admin/orders/{orderId}/status",
            admin.AccessToken,
            body: new { newStatus = "Pending" });
        request.Headers.Add("If-Match", $"\"{rowVersion}\"");
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var order = await Context.Orders.FirstAsync(o => o.Id == OrderId.From(orderId));
        order.Status.ToString().ShouldContain("Pending");
    }

    [SkippableFact]
    public async Task UpdateStatus_InvalidTransitionPendingToProcessing_ReturnsConflict()
    {
        var orderId = await SeedOrderAsync();
        var admin = await LoginAsAdminAsync("09121410002");

        var rowVersion = await GetRowVersionAsync(admin.AccessToken, orderId);
        using var first = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Patch,
            $"/api/v1/admin/orders/{orderId}/status",
            admin.AccessToken,
            body: new { newStatus = "Pending" });
        first.Headers.Add("If-Match", $"\"{rowVersion}\"");
        var firstResponse = await _client.SendAsync(first);
        firstResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var detailRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            $"/api/v1/admin/orders/{orderId}",
            admin.AccessToken);
        var detailResponse = await _client.SendAsync(detailRequest);
        detailResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var detailDocument = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        var allowedTransitions = detailDocument.RootElement.GetProperty("data").GetProperty("allowedTransitions");
        allowedTransitions.EnumerateArray().Select(t => t.GetString()).ShouldNotContain("Processing");

        var freshRowVersion = await GetRowVersionAsync(admin.AccessToken, orderId);
        using var second = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Patch,
            $"/api/v1/admin/orders/{orderId}/status",
            admin.AccessToken,
            body: new { newStatus = "Processing" });
        second.Headers.Add("If-Match", $"\"{freshRowVersion}\"");
        var secondResponse = await _client.SendAsync(second);

        secondResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task RefundPayment_ValidRefund_Returns200AndSecondRefundIsRejected()
    {
        var (paymentTransactionId, orderId) = await SeedPaidCheckoutAsync();
        var admin = await LoginAsAdminAsync("09121410003");

        using var refundRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            $"/api/v1/admin/payments/{orderId}/refunds",
            admin.AccessToken,
            body: new { reason = "customer request" });
        var refundResponse = await _client.SendAsync(refundRequest);

        refundResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var transaction = await Context.PaymentTransactions
            .FirstAsync(t => t.Id == PaymentTransactionId.From(paymentTransactionId));
        transaction.Status.ShouldBe(PaymentStatus.Refunded);

        using var secondRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            $"/api/v1/admin/payments/{orderId}/refunds",
            admin.AccessToken,
            body: new { reason = "duplicate refund" });
        var secondResponse = await _client.SendAsync(secondRequest);

        ((int)secondResponse.StatusCode).ShouldNotBe(200);
    }

    private async Task<FactoryLoginResult> LoginAsAdminAsync(string phone)
    {
        var user = await SeedUserAsync(phone: phone);
        user.PromoteToAdmin();
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return await FactoryAuthHelper.LoginAsync(_factory, _client, phone);
    }

    private async Task<string> GetRowVersionAsync(string accessToken, Guid orderId)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            $"/api/v1/admin/orders/{orderId}",
            accessToken);
        var response = await _client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var rowVersion = document.RootElement.GetProperty("data").GetProperty("rowVersion").GetString();
        rowVersion.ShouldNotBeNullOrWhiteSpace();
        return rowVersion!;
    }

    private async Task<Guid> SeedOrderAsync()
    {
        var owner = await SeedUserAsync(phone: "09121410999");
        var (brand, category) = await SeedBrandWithCategoryAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Admin Flow Product {suffix}")
            .WithSlug($"admin-flow-product-{suffix}")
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

        var snapshot = new OrderItemSnapshotBuilder()
            .WithVariantId(variant.Id)
            .WithProductId(product.Id)
            .WithProductName(product.Name)
            .WithSku(variant.Sku)
            .WithUnitPrice(100_000m)
            .WithQuantity(1)
            .Build();
        var order = new OrderBuilder()
            .WithUserId(owner.Id)
            .WithItemSnapshots(snapshot)
            .Build();
        order.ClearDomainEvents();
        Context.Orders.Add(order);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return order.Id.Value;
    }

    private async Task<(Guid PaymentTransactionId, Guid OrderId)> SeedPaidCheckoutAsync()
    {
        var (brand, category) = await SeedBrandWithCategoryAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Refund Product {suffix}")
            .WithSlug($"refund-product-{suffix}")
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

        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121410004");

        using var addressRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/profile/addresses",
            login.AccessToken,
            body: new
            {
                title = "Home",
                receiverName = "Test User",
                phoneNumber = "09121410004",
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
            body: new { variantId = variant.Id.Value, quantity = 1 });
        var cartResponse = await _client.SendAsync(cartRequest);
        cartResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var getCartRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            "/api/v1/cart",
            login.AccessToken);
        var getCartResponse = await _client.SendAsync(getCartRequest);
        getCartResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cartId = await ReadDataGuidAsync(getCartResponse, "id");

        using var checkoutRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/orders",
            login.AccessToken,
            body: new
            {
                cartId,
                shippingId = shipping.Id.Value,
                addressId,
                paymentGateway = "ZarinPal",
                idempotencyKey = Guid.NewGuid(),
            });
        var checkoutResponse = await _client.SendAsync(checkoutRequest);
        checkoutResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var orderId = await ReadDataGuidAsync(checkoutResponse, "orderId");

        var verifyResponse = await _client.GetAsync(
            "/api/v1/payments/verify?authority=FAKE-AUTHORITY-1&status=OK");
        verifyResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var paymentsRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            $"/api/v1/payments/orders/{orderId}",
            login.AccessToken);
        var paymentsResponse = await _client.SendAsync(paymentsRequest);
        paymentsResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var document = JsonDocument.Parse(await paymentsResponse.Content.ReadAsStringAsync());
        var paymentTransactionId = document.RootElement.GetProperty("data")[0].GetProperty("id").GetGuid();
        return (paymentTransactionId, orderId);
    }

    private static async Task<Guid> ReadDataGuidAsync(HttpResponseMessage response, string propertyName)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("data").GetProperty(propertyName).GetGuid();
    }
}

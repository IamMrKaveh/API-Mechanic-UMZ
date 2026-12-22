using System.Net;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Auth;

[Collection(nameof(DatabaseCollection))]
public sealed class AuthAccessMatrixEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task AdminUsers_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync("/api/v1/admin/users");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [SkippableFact]
    public async Task AdminUsers_WithCustomerToken_Returns403()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121120001");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get, "/api/v1/admin/users", login.AccessToken);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [SkippableFact]
    public async Task AdminUsers_WithAdminToken_Returns200()
    {
        var adminUser = await SeedUserAsync(phone: "09121120002");
        adminUser.PromoteToAdmin();
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121120002");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get, "/api/v1/admin/users", login.AccessToken);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [SkippableFact]
    public async Task AdminUsers_WithTamperedToken_Returns401()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121120003");
        var tampered = TamperSignature(login.AccessToken);

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get, "/api/v1/admin/users", tampered);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [SkippableFact]
    public async Task OrderDetails_OtherUserOrder_Returns404_OwnerReturns200()
    {
        var ownerLogin = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121120004");
        var otherLogin = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121120005");

        var (brand, category) = await SeedBrandWithCategoryAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Idor Product {suffix}")
            .WithSlug($"idor-product-{suffix}")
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
            .WithUserId(UserId.From(ownerLogin.UserId))
            .WithItemSnapshots(snapshot)
            .Build();
        order.ClearDomainEvents();
        Context.Orders.Add(order);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        using var otherRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get, $"/api/v1/orders/{order.Id.Value}", otherLogin.AccessToken);
        var otherResponse = await _client.SendAsync(otherRequest);

        otherResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var ownerRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get, $"/api/v1/orders/{order.Id.Value}", ownerLogin.AccessToken);
        var ownerResponse = await _client.SendAsync(ownerRequest);

        ownerResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static string TamperSignature(string accessToken)
    {
        var parts = accessToken.Split('.');
        var signature = parts[2];
        var replacement = signature[0] == 'A' ? 'B' : 'A';
        parts[2] = replacement + signature[1..];
        return string.Join('.', parts);
    }
}

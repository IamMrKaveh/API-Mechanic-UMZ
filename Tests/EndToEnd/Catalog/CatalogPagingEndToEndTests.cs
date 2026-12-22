using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Catalog;

[Collection(nameof(DatabaseCollection))]
public sealed class CatalogPagingEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task GetCatalog_PageZero_ReturnsBadRequest()
    {
        var response = await _client.GetAsync("/api/v1/products/catalog?page=0&pageSize=10");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task GetCatalog_PageSizeZero_ReturnsBadRequest()
    {
        var response = await _client.GetAsync("/api/v1/products/catalog?page=1&pageSize=0");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task GetCatalog_PageSizeAboveMax_ReturnsBadRequest()
    {
        var response = await _client.GetAsync("/api/v1/products/catalog?page=1&pageSize=101");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task GetCatalog_PageSizeAtMax_ReturnsOkWithSeededProducts()
    {
        await SeedProductsAsync(count: 3);

        var response = await _client.GetAsync("/api/v1/products/catalog?page=1&pageSize=100");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = document.RootElement.GetProperty("data");
        data.GetProperty("totalCount").GetInt32().ShouldBeGreaterThanOrEqualTo(3);
        data.GetProperty("items").EnumerateArray().Count().ShouldBeGreaterThanOrEqualTo(3);
    }

    [SkippableFact]
    public async Task GetCatalog_PageBeyondResults_ReturnsOkWithEmptyItems()
    {
        await SeedProductsAsync(count: 2);

        var response = await _client.GetAsync("/api/v1/products/catalog?page=999&pageSize=10");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = document.RootElement.GetProperty("data");
        data.GetProperty("items").EnumerateArray().Count().ShouldBe(0);
        data.GetProperty("totalCount").GetInt32().ShouldBeGreaterThanOrEqualTo(2);
    }

    [SkippableFact]
    public async Task GetProducts_PageSizeAboveMax_ReturnsBadRequest()
    {
        var response = await _client.GetAsync("/api/v1/products?page=1&pageSize=101");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task GetProducts_ValidPaging_ReturnsOk()
    {
        await SeedProductsAsync(count: 2);

        var response = await _client.GetAsync("/api/v1/products?page=1&pageSize=10");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("data").GetProperty("totalCount").GetInt32()
            .ShouldBeGreaterThanOrEqualTo(2);
    }

    [SkippableFact]
    public async Task SearchProducts_ValidQuery_ReturnsOk()
    {
        var response = await _client.GetAsync("/api/v1/search/products?q=merge&page=1&pageSize=10");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [SkippableFact]
    public async Task SearchProducts_NegativeMinPrice_ReturnsBadRequest()
    {
        var response = await _client.GetAsync("/api/v1/search/products?q=test&minPrice=-5&page=1&pageSize=10");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [SkippableFact]
    public async Task SearchProducts_MinPriceGreaterThanMaxPrice_ReturnsBadRequest()
    {
        var response = await _client.GetAsync("/api/v1/search/products?q=test&minPrice=100&maxPrice=10&page=1&pageSize=10");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task SeedProductsAsync(int count)
    {
        var (brand, category) = await SeedBrandWithCategoryAsync();
        for (var i = 0; i < count; i++)
        {
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var product = new ProductBuilder()
                .WithName($"Paging Product {suffix}")
                .WithSlug($"paging-product-{suffix}")
                .WithBrandId(brand.Id)
                .WithCategoryId(category.Id)
                .Build();
            product.ClearDomainEvents();
            Context.Products.Add(product);
        }

        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }
}

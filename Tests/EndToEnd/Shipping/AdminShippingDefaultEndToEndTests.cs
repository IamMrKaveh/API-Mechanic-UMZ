using System.Net;
using Domain.Shipping.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Shipping;

[Collection(nameof(DatabaseCollection))]
public sealed class AdminShippingDefaultEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task SetDefault_AsAdmin_MakesTargetTheOnlyDefault()
    {
        var (defaultShippingId, otherShippingId) = await SeedShippingsAsync();
        var admin = await LoginAsAdminAsync("09121540001");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Patch,
            $"/api/v1/admin/shipping/{otherShippingId}/default",
            admin.AccessToken);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var defaults = await Context.Shippings.Where(s => s.IsDefault).ToListAsync();
        defaults.Count.ShouldBe(1);
        defaults[0].Id.ShouldBe(ShippingId.From(otherShippingId));
        defaults[0].Id.Value.ShouldNotBe(defaultShippingId);
    }

    [SkippableFact]
    public async Task SetDefault_OnAlreadyDefaultShipping_KeepsSingleDefault()
    {
        var (defaultShippingId, _) = await SeedShippingsAsync();
        var admin = await LoginAsAdminAsync("09121540002");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Patch,
            $"/api/v1/admin/shipping/{defaultShippingId}/default",
            admin.AccessToken);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var defaults = await Context.Shippings.Where(s => s.IsDefault).ToListAsync();
        defaults.Count.ShouldBe(1);
        defaults[0].Id.Value.ShouldBe(defaultShippingId);
    }

    [SkippableFact]
    public async Task SetDefault_AsRegularUser_ReturnsForbidden()
    {
        var (_, otherShippingId) = await SeedShippingsAsync();
        var user = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121540003");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Patch,
            $"/api/v1/admin/shipping/{otherShippingId}/default",
            user.AccessToken);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<(Guid DefaultShippingId, Guid OtherShippingId)> SeedShippingsAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var defaultShipping = new ShippingBuilder()
            .WithName($"Express {suffix}")
            .WithBaseCost(40_000m, "IRT")
            .AsDefault()
            .ClearEventsAfterBuild()
            .Build();
        var otherShipping = new ShippingBuilder()
            .WithName($"Standard {suffix}")
            .WithBaseCost(25_000m, "IRT")
            .Build();
        Context.Shippings.AddRange(defaultShipping, otherShipping);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return (defaultShipping.Id.Value, otherShipping.Id.Value);
    }

    private async Task<FactoryLoginResult> LoginAsAdminAsync(string phone)
    {
        var user = await SeedUserAsync(phone: phone);
        user.PromoteToAdmin();
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return await FactoryAuthHelper.LoginAsync(_factory, _client, phone);
    }
}

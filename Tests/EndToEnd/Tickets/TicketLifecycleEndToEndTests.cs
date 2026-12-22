using System.Net;
using System.Text.Json;
using Domain.Support.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Tickets;

[Collection(nameof(DatabaseCollection))]
public sealed class TicketLifecycleEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task TicketLifecycle_CreateAdminReplyOwnerClose_TransitionsAcrossActors()
    {
        var owner = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121640001");
        var admin = await LoginAsAdminAsync("09121640002");

        var ticketId = await CreateTicketAsync(owner);

        Context.ChangeTracker.Clear();
        var created = await Context.Tickets.FirstAsync(t => t.Id == TicketId.From(ticketId));
        created.IsOpen.ShouldBeTrue();

        using var adminReplyRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            $"/api/v1/admin/tickets/{ticketId}/replies",
            admin.AccessToken,
            body: new { message = "Support team is checking this issue." });
        var adminReplyResponse = await _client.SendAsync(adminReplyRequest);
        adminReplyResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var afterReply = await Context.Tickets.FirstAsync(t => t.Id == TicketId.From(ticketId));
        afterReply.IsAwaitingReply.ShouldBeTrue();

        var messageCount = await Context.TicketMessages.CountAsync(m => m.TicketId == TicketId.From(ticketId));
        messageCount.ShouldBe(2);

        using var closeRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Patch,
            $"/api/v1/tickets/{ticketId}/status",
            owner.AccessToken);
        var closeResponse = await _client.SendAsync(closeRequest);
        closeResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var closed = await Context.Tickets.FirstAsync(t => t.Id == TicketId.From(ticketId));
        closed.IsClosed.ShouldBeTrue();
    }

    [SkippableFact]
    public async Task GetTicketDetails_OtherUser_ReturnsNotFound()
    {
        var owner = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121640011");
        var other = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121640012");
        var ticketId = await CreateTicketAsync(owner);

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            $"/api/v1/tickets/{ticketId}",
            other.AccessToken);
        var response = await _client.SendAsync(request);

        ((int)response.StatusCode).ShouldBeOneOf(403, 404);

        Context.ChangeTracker.Clear();
        var stillOpen = await Context.Tickets.FirstAsync(t => t.Id == TicketId.From(ticketId));
        stillOpen.IsOpen.ShouldBeTrue();
    }

    [SkippableFact]
    public async Task CreateTicket_WithValidData_ReturnsOkWithTicketId()
    {
        var owner = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121640021");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/tickets",
            owner.AccessToken,
            body: new
            {
                subject = "Order delivery delay",
                category = "General",
                priority = "Normal",
                message = "My order has not arrived yet.",
            });
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var ticketId = await ReadDataGuidAsync(response, "id");
        ticketId.ShouldNotBe(Guid.Empty);
    }

    private async Task<Guid> CreateTicketAsync(FactoryLoginResult login)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/tickets",
            login.AccessToken,
            body: new
            {
                subject = "Order delivery delay",
                category = "General",
                priority = "Normal",
                message = "My order has not arrived yet.",
            });
        var response = await _client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadDataGuidAsync(response, "id");
    }

    private async Task<FactoryLoginResult> LoginAsAdminAsync(string phone)
    {
        var user = await SeedUserAsync(phone: phone);
        user.PromoteToAdmin();
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return await FactoryAuthHelper.LoginAsync(_factory, _client, phone);
    }

    private static async Task<Guid> ReadDataGuidAsync(HttpResponseMessage response, string propertyName)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("data").GetProperty(propertyName).GetGuid();
    }
}

using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Audit;

[Collection(nameof(DatabaseCollection))]
public sealed class AuditCsvExportEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task ExportCsv_AsAdmin_ReturnsCsvContentWithSeededRows()
    {
        var admin = await LoginAsAdminAsync("09121520001");
        await SeedAuditLogsAsync();

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            "/api/v1/admin/audit-logs/export/csv",
            admin.AccessToken);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = document.RootElement.GetProperty("data");
        data.GetProperty("contentType").GetString().ShouldBe("text/csv");
        data.GetProperty("fileName").GetString()!.ShouldContain(".csv");

        var csv = Encoding.UTF8.GetString(Convert.FromBase64String(data.GetProperty("fileContent").GetString()!));
        csv.ShouldContain("Id,UserId,EventType,Action,IpAddress,EntityType,EntityId,CreatedAt");
        csv.ShouldContain("FactoryCsvExportProbeAction");
    }

    [SkippableFact]
    public async Task ExportCsv_AsRegularUser_ReturnsForbidden()
    {
        var user = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121520002");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            "/api/v1/admin/audit-logs/export/csv",
            user.AccessToken);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [SkippableFact]
    public async Task ExportCsv_AsAnonymous_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/api/v1/admin/audit-logs/export/csv");

        ((int)response.StatusCode).ShouldBeOneOf(401, 403);
    }

    private async Task<FactoryLoginResult> LoginAsAdminAsync(string phone)
    {
        var user = await SeedUserAsync(phone: phone);
        user.PromoteToAdmin();
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return await FactoryAuthHelper.LoginAsync(_factory, _client, phone);
    }

    private async Task SeedAuditLogsAsync()
    {
        var first = new AuditLogBuilder()
            .WithEventType("FactoryProbe")
            .WithAction("FactoryCsvExportProbeAction")
            .WithIpAddress("127.0.0.1")
            .WithEntityType("Cart")
            .WithEntityId(Guid.NewGuid().ToString())
            .Build();
        var second = new AuditLogBuilder()
            .WithEventType("FactoryProbe")
            .WithAction("SecondProbeAction")
            .WithIpAddress("127.0.0.1")
            .Build();
        Context.AuditLogs.AddRange(first, second);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }
}

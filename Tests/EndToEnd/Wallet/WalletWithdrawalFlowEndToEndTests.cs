using System.Net;
using System.Text.Json;
using Domain.User.ValueObjects;
using WalletAggregate = Domain.Wallet.Aggregates.Wallet;
using Microsoft.AspNetCore.Mvc.Testing;
using SharedKernel.ValueObjects;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Wallet;

[Collection(nameof(DatabaseCollection))]
public sealed class WalletWithdrawalFlowEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task RequestWithdrawal_ThenAdminApprove_DebitsWalletOnceAndSecondApproveRejected()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121420001");
        await SeedWalletBalanceAsync(login.UserId, 1_000_000m);

        var withdrawalId = await RequestWithdrawalAsync(login.AccessToken, 100_000m);

        Context.ChangeTracker.Clear();
        var walletAfterRequest = await LoadWalletAsync(login.UserId);
        walletAfterRequest.AvailableBalance.Amount.ShouldBe(900_000m);

        var admin = await LoginAsAdminAsync("09121420002");
        using var approveRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            $"/api/v1/admin/wallets/withdrawals/{withdrawalId}/approve",
            admin.AccessToken);
        var approveResponse = await _client.SendAsync(approveRequest);
        approveResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var walletAfterApprove = await LoadWalletAsync(login.UserId);
        walletAfterApprove.Balance.Amount.ShouldBe(1_000_000m);
        walletAfterApprove.AvailableBalance.Amount.ShouldBe(900_000m);

        using var markPaidRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            $"/api/v1/admin/wallets/withdrawals/{withdrawalId}/mark-paid",
            admin.AccessToken,
            body: new { bankReferenceNumber = "BANK-REF-1" });
        var markPaidResponse = await _client.SendAsync(markPaidRequest);
        markPaidResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var walletAfterPaid = await LoadWalletAsync(login.UserId);
        walletAfterPaid.Balance.Amount.ShouldBe(900_000m);
        walletAfterPaid.AvailableBalance.Amount.ShouldBe(900_000m);

        using var secondApproveRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            $"/api/v1/admin/wallets/withdrawals/{withdrawalId}/approve",
            admin.AccessToken);
        var secondApproveResponse = await _client.SendAsync(secondApproveRequest);
        ((int)secondApproveResponse.StatusCode).ShouldNotBe(200);
    }

    [SkippableFact]
    public async Task RequestWithdrawal_ThenAdminReject_RestoresAvailableBalance()
    {
        var login = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121420003");
        await SeedWalletBalanceAsync(login.UserId, 1_000_000m);

        var withdrawalId = await RequestWithdrawalAsync(login.AccessToken, 100_000m);

        var admin = await LoginAsAdminAsync("09121420004");
        using var rejectRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            $"/api/v1/admin/wallets/withdrawals/{withdrawalId}/reject",
            admin.AccessToken,
            body: new { reason = "invalid iban" });
        var rejectResponse = await _client.SendAsync(rejectRequest);
        rejectResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var wallet = await LoadWalletAsync(login.UserId);
        wallet.Balance.Amount.ShouldBe(1_000_000m);
        wallet.AvailableBalance.Amount.ShouldBe(1_000_000m);
    }

    private async Task<Guid> RequestWithdrawalAsync(string accessToken, decimal amount)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            "/api/v1/wallet/withdrawals",
            accessToken,
            body: new
            {
                amount,
                iban = "IR580540105180021273113007",
                accountHolder = "Test User",
                description = "test withdrawal",
            });
        var response = await _client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("data").GetGuid();
    }

    private async Task SeedWalletBalanceAsync(Guid userId, decimal amount)
    {
        var existing = await Context.Wallets.FirstOrDefaultAsync(w => w.OwnerId == UserId.From(userId));
        WalletAggregate wallet;
        if (existing is null)
        {
            wallet = new WalletBuilder().WithOwnerId(UserId.From(userId)).Build();
            wallet.ClearDomainEvents();
            Context.Wallets.Add(wallet);
        }
        else
        {
            wallet = existing;
        }

        wallet.Credit(
            Money.Create(amount, "IRT"),
            "test seed",
            $"seed-{Guid.NewGuid():N}",
            TestClock.UtcNow);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
    }

    private async Task<WalletAggregate> LoadWalletAsync(Guid userId)
    {
        var wallet = await Context.Wallets
            .Include(w => w.Reservations)
            .FirstAsync(w => w.OwnerId == UserId.From(userId));
        return wallet;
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

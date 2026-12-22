using System.Net;
using Domain.Notification.ValueObjects;
using Domain.Review.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Access;

[Collection(nameof(DatabaseCollection))]
public sealed class IdorMatrixEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task AdminWalletBalance_OtherUser_ReturnsForbiddenAdmin_ReturnsOk()
    {
        var owner = await SeedUserAsync(phone: "09121610001");
        var other = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121610002");
        var admin = await LoginAsAdminAsync("09121610003");

        using var otherRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            $"/api/v1/admin/wallets/{owner.Id.Value}/balance",
            other.AccessToken);
        var otherResponse = await _client.SendAsync(otherRequest);

        otherResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using var adminRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            $"/api/v1/admin/wallets/{owner.Id.Value}/balance",
            admin.AccessToken);
        var adminResponse = await _client.SendAsync(adminRequest);

        adminResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [SkippableFact]
    public async Task MarkNotificationRead_OtherUser_ReturnsUnprocessableAndStaysUnreadOwner_Succeeds()
    {
        var owner = await SeedUserAsync(phone: "09121610011");
        var notification = new NotificationBuilder()
            .WithUserId(owner.Id)
            .WithTitle("Owner notification")
            .WithMessage("Private message body")
            .Build();
        Context.Notifications.Add(notification);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var other = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121610012");
        var ownerLogin = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121610011");

        using var otherRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Patch,
            $"/api/v1/notifications/{notification.Id.Value}/read",
            other.AccessToken);
        var otherResponse = await _client.SendAsync(otherRequest);

        otherResponse.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        Context.ChangeTracker.Clear();
        var stored = await Context.Notifications.FirstAsync(n => n.Id == NotificationId.From(notification.Id.Value));
        stored.IsRead.ShouldBeFalse();

        using var ownerRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Patch,
            $"/api/v1/notifications/{notification.Id.Value}/read",
            ownerLogin.AccessToken);
        var ownerResponse = await _client.SendAsync(ownerRequest);

        ownerResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var afterOwner = await Context.Notifications.FirstAsync(n => n.Id == NotificationId.From(notification.Id.Value));
        afterOwner.IsRead.ShouldBeTrue();
    }

    [SkippableFact]
    public async Task DeleteNotification_OtherUser_ReturnsUnprocessableAndRowRemains()
    {
        var owner = await SeedUserAsync(phone: "09121610021");
        var notification = new NotificationBuilder()
            .WithUserId(owner.Id)
            .WithTitle("Owner notification")
            .WithMessage("Private message body")
            .Build();
        Context.Notifications.Add(notification);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var other = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121610022");

        using var otherRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Delete,
            $"/api/v1/notifications/{notification.Id.Value}",
            other.AccessToken);
        var otherResponse = await _client.SendAsync(otherRequest);

        otherResponse.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        Context.ChangeTracker.Clear();
        var stillExists = await Context.Notifications.AnyAsync(n => n.Id == NotificationId.From(notification.Id.Value));
        stillExists.ShouldBeTrue();
    }

    [SkippableFact]
    public async Task DeleteOwnReview_OtherUser_ReturnsForbiddenAndReviewStaysActive()
    {
        var reviewId = await SeedReviewAsync();
        var other = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121610032");

        using var otherRequest = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Delete,
            $"/api/v1/reviews/me/{reviewId}",
            other.AccessToken);
        var otherResponse = await _client.SendAsync(otherRequest);

        otherResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        Context.ChangeTracker.Clear();
        var review = await Context.ProductReviews.FirstAsync(r => r.Id == ReviewId.From(reviewId));
        review.IsDeleted.ShouldBeFalse();
    }

    [SkippableFact]
    public async Task GetAuditLogById_RegularUser_ReturnsForbidden()
    {
        var auditLog = new AuditLogBuilder()
            .WithEventType("FactoryProbe")
            .WithAction("IdorProbeAction")
            .Build();
        Context.AuditLogs.Add(auditLog);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var user = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121610041");

        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Get,
            $"/api/v1/admin/audit-logs/{auditLog.Id.Value}",
            user.AccessToken);
        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<FactoryLoginResult> LoginAsAdminAsync(string phone)
    {
        var user = await SeedUserAsync(phone: phone);
        user.PromoteToAdmin();
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return await FactoryAuthHelper.LoginAsync(_factory, _client, phone);
    }

    private async Task<Guid> SeedReviewAsync()
    {
        var (brand, category) = await SeedBrandWithCategoryAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Idor Review Product {suffix}")
            .WithSlug($"idor-review-product-{suffix}")
            .WithBrandId(brand.Id)
            .WithCategoryId(category.Id)
            .Build();
        product.ClearDomainEvents();
        Context.Products.Add(product);
        await Context.SaveChangesAsync();

        var author = await SeedUserAsync();
        var review = new ProductReviewBuilder()
            .WithProductId(product.Id)
            .WithUserId(author.Id)
            .WithRating(4)
            .WithTitle("Owner review")
            .WithComment("Review body owned by another user")
            .WithoutOrderId()
            .BuildApproved();
        review.ClearDomainEvents();
        Context.ProductReviews.Add(review);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        return review.Id.Value;
    }
}

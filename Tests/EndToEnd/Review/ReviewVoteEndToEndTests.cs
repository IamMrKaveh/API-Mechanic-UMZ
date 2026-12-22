using System.Net;
using Domain.Review.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Hosting;

namespace Tests.EndToEnd.Review;

[Collection(nameof(DatabaseCollection))]
public sealed class ReviewVoteEndToEndTests(PostgresContainerFixture fixture)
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
    public async Task LikeReview_SameUserLikesTwice_CountsSingleLike()
    {
        var reviewId = await SeedApprovedReviewAsync();
        var voter = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121530001");

        var first = await PostVoteAsync("like", reviewId, voter.AccessToken);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);

        var second = await PostVoteAsync("like", reviewId, voter.AccessToken);
        second.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var review = await Context.ProductReviews.FirstAsync(r => r.Id == ReviewId.From(reviewId));
        review.LikeCount.ShouldBe(1);
        review.DislikeCount.ShouldBe(0);
    }

    [SkippableFact]
    public async Task DislikeReview_AfterLike_SwitchesVoteFromLikeToDislike()
    {
        var reviewId = await SeedApprovedReviewAsync();
        var voter = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121530002");

        var like = await PostVoteAsync("like", reviewId, voter.AccessToken);
        like.StatusCode.ShouldBe(HttpStatusCode.OK);

        var dislike = await PostVoteAsync("dislike", reviewId, voter.AccessToken);
        dislike.StatusCode.ShouldBe(HttpStatusCode.OK);

        Context.ChangeTracker.Clear();
        var review = await Context.ProductReviews.FirstAsync(r => r.Id == ReviewId.From(reviewId));
        review.LikeCount.ShouldBe(0);
        review.DislikeCount.ShouldBe(1);
    }

    [SkippableFact]
    public async Task LikeReview_AsAnonymous_ReturnsUnauthorized()
    {
        var reviewId = await SeedApprovedReviewAsync();

        var response = await _client.PostAsync($"/api/v1/reviews/{reviewId}/like", content: null);

        ((int)response.StatusCode).ShouldBeOneOf(401, 403);
    }

    [SkippableFact]
    public async Task LikeReview_OnMissingReview_ReturnsNotFound()
    {
        var voter = await FactoryAuthHelper.LoginAsync(_factory, _client, "09121530004");

        var response = await PostVoteAsync("like", Guid.NewGuid(), voter.AccessToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<HttpResponseMessage> PostVoteAsync(string vote, Guid reviewId, string accessToken)
    {
        using var request = FactoryAuthHelper.CreateAuthedRequest(
            HttpMethod.Post,
            $"/api/v1/reviews/{reviewId}/{vote}",
            accessToken);
        return await _client.SendAsync(request);
    }

    private async Task<Guid> SeedApprovedReviewAsync()
    {
        var (brand, category) = await SeedBrandWithCategoryAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Review Vote Product {suffix}")
            .WithSlug($"review-vote-product-{suffix}")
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
            .WithRating(5)
            .WithTitle("Great product")
            .WithComment("Factory review probe comment")
            .WithoutOrderId()
            .BuildApproved();
        review.ClearDomainEvents();
        Context.ProductReviews.Add(review);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        return review.Id.Value;
    }
}

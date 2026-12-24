using Application.Campaign.Contracts;
using Application.Loyalty.Contracts;
using Domain.Campaign.Entities;
using SharedKernel.Exceptions;
using Application.Campaign.Services;
using Domain.Campaign.Enums;
using Domain.Campaign.Interfaces;
using Domain.Campaign.ValueObjects;
using Domain.Variant.ValueObjects;
using SharedContracts.FeatureManagement;
using CampaignEntity = Domain.Campaign.Aggregates.Campaign;

namespace Tests.Application.Campaign;

public class CampaignTests : HandlerTestBase
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    private readonly ICampaignRepository _repository = Substitute.For<ICampaignRepository>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();
    private readonly ILoyaltyService _loyalty = Substitute.For<ILoyaltyService>();

    public CampaignTests()
    {
        SetUtcNow(Now);
        _features.IsEnabledAsync(FeatureFlags.FlashSales).Returns(true);
        _loyalty.GetEarlyAccessHoursAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(0);
    }

    private static CampaignEntity NewCampaign(
        CampaignDiscountType discountType = CampaignDiscountType.Percentage,
        decimal discountValue = 20m,
        int? perUserLimit = null,
        bool allowDiscountCodes = false,
        DateTime? startAt = null,
        DateTime? endAt = null,
        params (CampaignTargetType Type, Guid TargetId)[] targets)
    {
        var resolvedTargets = targets.Length == 0
            ? [(CampaignTargetType.Variant, Guid.NewGuid())]
            : targets.ToList();

        return CampaignEntity.Create(
            "کمپین تست",
            null,
            startAt ?? Now.AddHours(-1),
            endAt ?? Now.AddHours(2),
            10,
            discountType,
            discountValue,
            perUserLimit,
            allowDiscountCodes,
            resolvedTargets,
            [],
            Now);
    }

    [Fact]
    public void PercentageCampaign_RoundsTheDiscountedPrice()
    {
        var campaign = NewCampaign(CampaignDiscountType.Percentage, 15m);

        campaign.CalculatePrice(100_000m).ShouldBe(85_000m);
        campaign.CalculatePrice(99_999m).ShouldBe(84_999m);
    }

    [Fact]
    public void FixedPriceCampaign_NeverRaisesThePriceAboveNormal()
    {
        var campaign = NewCampaign(CampaignDiscountType.FixedPrice, 150_000m);

        campaign.CalculatePrice(100_000m).ShouldBe(100_000m);
        campaign.CalculatePrice(200_000m).ShouldBe(150_000m);
    }

    [Fact]
    public void Campaign_RequiresValidWindowAndTargets()
    {
        Should.Throw<DomainException>(() => CampaignEntity.Create(
            "x", null, Now, Now.AddHours(-1), 0, CampaignDiscountType.Percentage, 10m, null, false,
            [(CampaignTargetType.Variant, Guid.NewGuid())], [], Now));

        Should.Throw<DomainException>(() => CampaignEntity.Create(
            "x", null, Now, Now.AddHours(1), 0, CampaignDiscountType.Percentage, 10m, null, false,
            [], [], Now));
    }

    [Fact]
    public async Task EffectivePriceResolver_AppliesTheHighestPriorityCampaign()
    {
        var variantId = VariantId.NewId();
        var productId = Guid.NewGuid();
        var lowPriority = NewCampaign(CampaignDiscountType.Percentage, 10m,
            targets: (CampaignTargetType.Variant, variantId.Value));
        var highPriority = CampaignEntity.Create(
            "اولویت بالا", null, Now.AddHours(-1), Now.AddHours(2), 50,
            CampaignDiscountType.Percentage, 30m, null, false,
            [(CampaignTargetType.Product, productId)], [], Now);

        _repository.GetVariantContextsAsync(Arg.Any<IReadOnlyCollection<VariantId>>(), Arg.Any<CancellationToken>())
            .Returns([new VariantCampaignContext(variantId, productId, Guid.NewGuid(), 100_000m)]);
        _repository.ListActiveAsync(Now, Arg.Any<CancellationToken>())
            .Returns([lowPriority, highPriority]);

        var resolver = new EffectivePriceResolver(_repository, _loyalty, _features, DateTimeProvider);
        var prices = await resolver.ResolveAsync([variantId], null, CancellationToken.None);

        prices[variantId].UnitPrice.ShouldBe(70_000m);
        prices[variantId].CampaignId.ShouldBe(highPriority.Id.Value);
        prices[variantId].DiscountPercent.ShouldBe(30m);
    }

    [Fact]
    public async Task EffectivePriceResolver_ReturnsNormalPriceWhenTheFlagIsOff()
    {
        _features.IsEnabledAsync(FeatureFlags.FlashSales).Returns(false);

        var variantId = VariantId.NewId();
        _repository.GetVariantContextsAsync(Arg.Any<IReadOnlyCollection<VariantId>>(), Arg.Any<CancellationToken>())
            .Returns([new VariantCampaignContext(variantId, Guid.NewGuid(), Guid.NewGuid(), 100_000m)]);

        var resolver = new EffectivePriceResolver(_repository, _loyalty, _features, DateTimeProvider);
        var prices = await resolver.ResolveAsync([variantId], null, CancellationToken.None);

        prices[variantId].UnitPrice.ShouldBe(100_000m);
        prices[variantId].HasCampaign.ShouldBeFalse();
    }

    [Fact]
    public async Task QuotaService_ReturnsFailureWhenTheQuotaIsExhausted()
    {
        var variantId = VariantId.NewId();
        var campaignId = Guid.NewGuid();

        _repository.TryClaimQuotaAsync(CampaignId.From(campaignId), variantId, 1, Arg.Any<CancellationToken>())
            .Returns(false);

        var service = new CampaignQuotaService(_repository, _features, DateTimeProvider);
        var result = await service.ClaimAsync(
            [(campaignId, variantId, 1)],
            Guid.NewGuid(),
            Guid.NewGuid(),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _repository.DidNotReceive().AddClaimAsync(Arg.Any<CampaignClaim>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QuotaService_ReleasesEachClaimOncePerOrder()
    {
        var variantId = VariantId.NewId();
        var campaignId = CampaignId.NewId();
        var orderId = Guid.NewGuid();
        var claim = CampaignClaim.Create(
            campaignId,
            variantId,
            orderId,
            Guid.NewGuid(),
            2,
            Now);

        _repository.ListClaimsByOrderAsync(orderId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CampaignClaim>>([claim]));

        var service = new CampaignQuotaService(_repository, _features, DateTimeProvider);
        await service.ReleaseForOrderAsync(orderId, CancellationToken.None);

        await _repository.Received(1).TryReleaseQuotaAsync(claim, Now, Arg.Any<CancellationToken>());
    }
}

using Application.Campaign.Contracts;
using Application.Loyalty.Contracts;
using Domain.Campaign.Aggregates;
using Domain.Campaign.Interfaces;
using CampaignEntity = Domain.Campaign.Aggregates.Campaign;
using Domain.Campaign.ValueObjects;
using Domain.Variant.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Campaign.Services;

public sealed class EffectivePriceResolver(
    ICampaignRepository campaignRepository,
    ILoyaltyService loyaltyService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider) : IEffectivePriceResolver
{
    public async Task<IReadOnlyDictionary<VariantId, EffectivePrice>> ResolveAsync(
        IReadOnlyCollection<VariantId> variantIds,
        Guid? userId,
        CancellationToken ct = default)
    {
        var result = new Dictionary<VariantId, EffectivePrice>();
        if (variantIds.Count == 0)
            return result;

        var distinct = variantIds.Distinct().ToList();
        var contexts = await campaignRepository.GetVariantContextsAsync(distinct, ct);

        foreach (var context in contexts)
        {
            result[context.VariantId] = new EffectivePrice(
                context.VariantId,
                context.SellingPrice,
                context.SellingPrice,
                null,
                null,
                null);
        }

        if (!await featureManager.IsEnabledAsync(FeatureFlags.FlashSales))
            return result;

        var now = dateTimeProvider.UtcNow;
        var campaigns = await campaignRepository.ListActiveAsync(now, ct);

        var earlyAccessHours = await loyaltyService.GetEarlyAccessHoursAsync(userId, ct);
        if (earlyAccessHours > 0)
        {
            var upcoming = await campaignRepository.ListActiveAsync(now.AddHours(earlyAccessHours), ct);
            campaigns = campaigns
                .Concat(upcoming.Where(c => c.StartAt > now))
                .DistinctBy(c => c.Id)
                .ToList();
        }

        if (campaigns.Count == 0)
            return result;

        var applicable = new Dictionary<VariantId, (CampaignEntity Campaign, decimal Price)>();

        foreach (var context in contexts)
        {
            foreach (var campaign in campaigns)
            {
                if (!Matches(campaign, context))
                    continue;

                var price = campaign.CalculatePrice(context.SellingPrice);
                if (price >= context.SellingPrice)
                    continue;

                if (campaign.PerUserLimit.HasValue && userId.HasValue)
                {
                    var claimed = await campaignRepository.GetUserClaimedQuantityAsync(
                        campaign.Id,
                        userId.Value,
                        ct);

                    if (claimed >= campaign.PerUserLimit.Value)
                        continue;
                }

                if (applicable.TryGetValue(context.VariantId, out var current))
                {
                    var better = campaign.Priority > current.Campaign.Priority
                        || (campaign.Priority == current.Campaign.Priority && price < current.Price);

                    if (!better)
                        continue;
                }

                applicable[context.VariantId] = (campaign, price);
            }
        }

        foreach (var (variantId, selection) in applicable)
        {
            var context = contexts.First(c => c.VariantId == variantId);
            var quota = selection.Campaign.Quotas.FirstOrDefault(q => q.VariantId == variantId);

            result[variantId] = new EffectivePrice(
                variantId,
                context.SellingPrice,
                selection.Price,
                selection.Campaign.Id.Value,
                selection.Campaign.EndAt,
                quota?.Remaining,
                selection.Campaign.AllowDiscountCodes);
        }

        return result;
    }

    private static bool Matches(CampaignEntity campaign, VariantCampaignContext context)
        => campaign.Targets.Any(target => target.TargetType switch
        {
            Domain.Campaign.Enums.CampaignTargetType.Variant => target.TargetId == context.VariantId.Value,
            Domain.Campaign.Enums.CampaignTargetType.Product => target.TargetId == context.ProductId,
            Domain.Campaign.Enums.CampaignTargetType.Category => target.TargetId == context.CategoryId,
            _ => false
        });
}

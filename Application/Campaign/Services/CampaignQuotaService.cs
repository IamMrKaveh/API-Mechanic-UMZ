using Application.Campaign.Contracts;
using Domain.Campaign.Entities;
using Domain.Campaign.Interfaces;
using Domain.Campaign.ValueObjects;
using Domain.Variant.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Campaign.Services;

public sealed class CampaignQuotaService(
    ICampaignRepository campaignRepository,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider) : ICampaignQuotaService
{
    public async Task<ServiceResult> ClaimAsync(
        IReadOnlyCollection<(Guid CampaignId, VariantId VariantId, int Quantity)> items,
        Guid orderId,
        Guid userId,
        CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.FlashSales))
            return ServiceResult.Success();

        if (items.Count == 0)
            return ServiceResult.Success();

        var now = dateTimeProvider.UtcNow;

        foreach (var item in items)
        {
            var campaignId = CampaignId.From(item.CampaignId);
            var claimed = await campaignRepository.TryClaimQuotaAsync(
                campaignId,
                item.VariantId,
                item.Quantity,
                ct);

            if (!claimed)
                return ServiceResult.Failure("سهمیه کمپین برای این محصول به پایان رسیده است.");

            var claim = CampaignClaim.Create(
                campaignId,
                item.VariantId,
                orderId,
                userId,
                item.Quantity,
                now);

            await campaignRepository.AddClaimAsync(claim, ct);
        }

        return ServiceResult.Success();
    }

    public async Task ReleaseForOrderAsync(Guid orderId, CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.FlashSales))
            return;

        var claims = await campaignRepository.ListClaimsByOrderAsync(orderId, ct);
        if (claims.Count == 0)
            return;

        var now = dateTimeProvider.UtcNow;

        foreach (var claim in claims)
        {
            await campaignRepository.TryReleaseQuotaAsync(claim, now, ct);
        }
    }
}

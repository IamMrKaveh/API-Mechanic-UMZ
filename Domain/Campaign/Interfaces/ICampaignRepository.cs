using Domain.Campaign.Aggregates;
using Domain.Campaign.Entities;
using Domain.Campaign.ValueObjects;
using Domain.Variant.ValueObjects;
using CampaignEntity = Domain.Campaign.Aggregates.Campaign;

namespace Domain.Campaign.Interfaces;

public interface ICampaignRepository
{
    Task<CampaignEntity?> GetByIdAsync(CampaignId id, CancellationToken ct = default);

    Task<IReadOnlyList<VariantCampaignContext>> GetVariantContextsAsync(
        IReadOnlyCollection<VariantId> variantIds,
        CancellationToken ct = default);

    Task<IReadOnlyList<CampaignEntity>> ListAsync(CancellationToken ct = default);

    Task<IReadOnlyList<CampaignEntity>> ListActiveAsync(DateTime now, CancellationToken ct = default);

    Task<IReadOnlyList<CampaignEntity>> ListDueToStartAsync(DateTime now, CancellationToken ct = default);

    Task<IReadOnlyList<CampaignEntity>> ListDueToEndAsync(DateTime now, CancellationToken ct = default);

    Task<int> GetUserClaimedQuantityAsync(
        CampaignId campaignId,
        Guid userId,
        CancellationToken ct = default);

    Task<bool> TryClaimQuotaAsync(
        CampaignId campaignId,
        VariantId variantId,
        int quantity,
        CancellationToken ct = default);

    Task<IReadOnlyList<CampaignClaim>> ListClaimsByOrderAsync(Guid orderId, CancellationToken ct = default);

    Task AddAsync(CampaignEntity campaign, CancellationToken ct = default);

    Task AddClaimAsync(CampaignClaim claim, CancellationToken ct = default);

    Task<bool> TryReleaseQuotaAsync(CampaignClaim claim, DateTime now, CancellationToken ct = default);

    void Update(CampaignEntity campaign);
}

using Domain.Campaign.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Domain.Campaign.Entities;

public sealed class CampaignQuota : Entity<CampaignQuotaId>
{
    private CampaignQuota()
    { }

    public CampaignId CampaignId { get; private set; } = default!;
    public VariantId VariantId { get; private set; } = default!;
    public int Quota { get; private set; }
    public int Claimed { get; private set; }

    public int Remaining => Quota - Claimed;

    public static CampaignQuota Create(CampaignId campaignId, VariantId variantId, int quota)
    {
        if (quota <= 0)
            throw new DomainException("سهمیه کمپین باید بزرگ‌تر از صفر باشد.");

        return new CampaignQuota
        {
            Id = CampaignQuotaId.NewId(),
            CampaignId = campaignId,
            VariantId = variantId,
            Quota = quota,
            Claimed = 0
        };
    }
}

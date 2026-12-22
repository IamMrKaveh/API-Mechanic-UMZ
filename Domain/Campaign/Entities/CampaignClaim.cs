using Domain.Campaign.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Domain.Campaign.Entities;

public sealed class CampaignClaim : Entity<CampaignClaimId>
{
    private CampaignClaim()
    { }

    public CampaignId CampaignId { get; private set; } = default!;
    public VariantId VariantId { get; private set; } = default!;
    public Guid OrderId { get; private set; }
    public Guid UserId { get; private set; }
    public int Quantity { get; private set; }
    public DateTime ClaimedAt { get; private set; }
    public DateTime? ReleasedAt { get; private set; }

    public bool IsReleased => ReleasedAt.HasValue;

    public static CampaignClaim Create(
        CampaignId campaignId,
        VariantId variantId,
        Guid orderId,
        Guid userId,
        int quantity,
        DateTime now)
    {
        if (orderId == Guid.Empty)
            throw new DomainException("شناسه سفارش الزامی است.");

        if (quantity <= 0)
            throw new DomainException("مقدار ادعای سهمیه باید بزرگ‌تر از صفر باشد.");

        return new CampaignClaim
        {
            Id = CampaignClaimId.NewId(),
            CampaignId = campaignId,
            VariantId = variantId,
            OrderId = orderId,
            UserId = userId,
            Quantity = quantity,
            ClaimedAt = now
        };
    }

    public void Release(DateTime now)
    {
        if (IsReleased) return;

        ReleasedAt = now;
    }
}

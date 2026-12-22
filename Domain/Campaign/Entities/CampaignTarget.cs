using Domain.Campaign.Enums;
using Domain.Campaign.ValueObjects;

namespace Domain.Campaign.Entities;

public sealed class CampaignTarget : Entity<CampaignTargetId>
{
    private CampaignTarget()
    { }

    public CampaignId CampaignId { get; private set; } = default!;
    public CampaignTargetType TargetType { get; private set; }
    public Guid TargetId { get; private set; }

    public static CampaignTarget Create(CampaignTargetType targetType, Guid targetId)
    {
        if (targetId == Guid.Empty)
            throw new DomainException("شناسه هدف کمپین الزامی است.");

        return new CampaignTarget
        {
            Id = CampaignTargetId.NewId(),
            TargetType = targetType,
            TargetId = targetId
        };
    }
}

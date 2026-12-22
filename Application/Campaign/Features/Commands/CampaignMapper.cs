using Application.Campaign.Features.Shared;
using Domain.Campaign.Enums;
using CampaignEntity = Domain.Campaign.Aggregates.Campaign;

namespace Application.Campaign.Features.Commands;

public static class CampaignMapper
{
    public static CampaignDto ToDto(CampaignEntity campaign) => new()
    {
        Id = campaign.Id.Value,
        Name = campaign.Name,
        Description = campaign.Description,
        Status = campaign.Status.ToString(),
        StartAt = campaign.StartAt,
        EndAt = campaign.EndAt,
        Priority = campaign.Priority,
        DiscountType = campaign.DiscountType.ToString(),
        DiscountValue = campaign.DiscountValue,
        PerUserLimit = campaign.PerUserLimit,
        AllowDiscountCodes = campaign.AllowDiscountCodes,
        Targets = campaign.Targets
            .Select(t => new CampaignTargetDto
            {
                TargetType = t.TargetType.ToString(),
                TargetId = t.TargetId
            })
            .ToList(),
        Quotas = campaign.Quotas
            .Select(q => new CampaignQuotaDto
            {
                VariantId = q.VariantId.Value,
                Quota = q.Quota,
                Claimed = q.Claimed
            })
            .ToList()
    };
}

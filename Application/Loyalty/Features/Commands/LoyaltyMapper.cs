using Application.Loyalty.Features.Shared;
using Domain.Loyalty.Aggregates;
using Domain.Loyalty.Entities;

namespace Application.Loyalty.Features.Commands;

public static class LoyaltyMapper
{
    public static LoyaltyTierDto ToDto(LoyaltyTier tier) => new()
    {
        Id = tier.Id.Value,
        Name = tier.Name,
        MinSpend = tier.MinSpend,
        EarnMultiplier = tier.EarnMultiplier,
        FreeShipping = tier.FreeShipping,
        EarlyCampaignAccessHours = tier.EarlyCampaignAccessHours,
        IsActive = tier.IsActive
    };

    public static LoyaltyEntryDto ToDto(LoyaltyEntry entry) => new()
    {
        Id = entry.Id.Value,
        Reason = entry.Reason.ToString(),
        Bucket = entry.Bucket.ToString(),
        Points = entry.Points,
        OrderId = entry.OrderId,
        Note = entry.Note,
        CreatedAt = entry.CreatedAt,
        ExpiresAt = entry.ExpiresAt
    };
}

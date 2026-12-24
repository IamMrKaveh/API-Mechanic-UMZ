namespace Application.Loyalty.Features.Shared;

public sealed record LoyaltyTierDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal MinSpend { get; init; }
    public decimal EarnMultiplier { get; init; }
    public bool FreeShipping { get; init; }
    public int EarlyCampaignAccessHours { get; init; }
    public bool IsActive { get; init; }
}

public sealed record LoyaltyEntryDto
{
    public Guid Id { get; init; }
    public string Reason { get; init; } = string.Empty;
    public string Bucket { get; init; } = string.Empty;
    public int Points { get; init; }
    public Guid? OrderId { get; init; }
    public string? Note { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ExpiresAt { get; init; }
}

public sealed record LoyaltyAccountDto
{
    public Guid UserId { get; init; }
    public int AvailablePoints { get; init; }
    public int PendingPoints { get; init; }
    public int ExpiringPoints { get; init; }
    public DateTime? NextExpiryAt { get; init; }
    public decimal EligibleSpend { get; init; }
    public decimal PointValue { get; init; }
    public decimal MaxRedemptionPercentage { get; init; }
    public LoyaltyTierDto? Tier { get; init; }
}

public sealed record LoyaltyRedemptionPreview(int Points, decimal Amount);

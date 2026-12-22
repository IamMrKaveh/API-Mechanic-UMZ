namespace Application.Referral.Features.Shared;

public sealed record ReferralRewardDto
{
    public Guid RefereeUserId { get; init; }
    public string Status { get; init; } = string.Empty;
    public decimal RewardAmount { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? RewardedAt { get; init; }
}

public sealed record MyReferralDto
{
    public string ReferralCode { get; init; } = string.Empty;
    public string ReferralLink { get; init; } = string.Empty;
    public int TotalInvited { get; init; }
    public int RewardedCount { get; init; }
    public int PendingCount { get; init; }
    public decimal TotalRewardAmount { get; init; }
    public IReadOnlyList<ReferralRewardDto> Rewards { get; init; } = [];
}

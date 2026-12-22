using Domain.Order.ValueObjects;
using Domain.Referral.Enums;
using Domain.Referral.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.Referral.Aggregates;

public sealed class ReferralRelation : AggregateRoot<ReferralId>
{
    private ReferralRelation()
    { }

    public UserId ReferrerUserId { get; private set; } = default!;
    public UserId RefereeUserId { get; private set; } = default!;
    public string ReferralCode { get; private set; } = string.Empty;
    public ReferralStatus Status { get; private set; }
    public OrderId? QualifiedOrderId { get; private set; }
    public decimal RewardAmount { get; private set; }
    public decimal RefereeRewardAmount { get; private set; }
    public string? HoldReason { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? RewardedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public static ReferralRelation Create(
        UserId referrerUserId,
        UserId refereeUserId,
        string referralCode,
        DateTime now)
    {
        if (referrerUserId == refereeUserId)
            throw new DomainException("خودارجاعی مجاز نیست.");

        return new ReferralRelation
        {
            Id = ReferralId.NewId(),
            ReferrerUserId = referrerUserId,
            RefereeUserId = refereeUserId,
            ReferralCode = referralCode.Trim().ToUpperInvariant(),
            Status = ReferralStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void MarkRewarded(OrderId orderId, decimal rewardAmount, decimal refereeRewardAmount, DateTime now)
    {
        if (Status != ReferralStatus.Pending)
            throw new DomainException("این ارجاع قابل پاداش نیست.");

        QualifiedOrderId = orderId;
        RewardAmount = rewardAmount;
        RefereeRewardAmount = refereeRewardAmount;
        Status = ReferralStatus.Rewarded;
        RewardedAt = now;
        UpdatedAt = now;
    }

    public void Hold(string reason, DateTime now)
    {
        if (Status is not (ReferralStatus.Pending or ReferralStatus.Rewarded))
            return;

        HoldReason = reason;
        Status = ReferralStatus.Held;
        UpdatedAt = now;
    }

    public void Reject(DateTime now)
    {
        if (Status == ReferralStatus.Rejected)
            return;

        Status = ReferralStatus.Rejected;
        UpdatedAt = now;
    }
}

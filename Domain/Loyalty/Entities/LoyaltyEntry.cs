using Domain.Loyalty.Enums;
using Domain.Loyalty.ValueObjects;

namespace Domain.Loyalty.Entities;

public sealed class LoyaltyEntry : Entity<LoyaltyEntryId>
{
    private LoyaltyEntry()
    { }

    public Guid UserId { get; private set; }
    public LoyaltyEntryReason Reason { get; private set; }
    public string Reference { get; private set; } = string.Empty;
    public PointsBucket Bucket { get; private set; }
    public int Points { get; private set; }
    public Guid? OrderId { get; private set; }
    public string? Note { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ExpiresAt { get; private set; }

    public static LoyaltyEntry Create(
        Guid userId,
        LoyaltyEntryReason reason,
        string reference,
        PointsBucket bucket,
        int points,
        DateTime now,
        Guid? orderId = null,
        string? note = null,
        DateTime? expiresAt = null)
    {
        if (userId == Guid.Empty)
            throw new DomainException("شناسه کاربر برای ردیف امتیاز الزامی است.");

        if (string.IsNullOrWhiteSpace(reference))
            throw new DomainException("کلید یکتای ردیف امتیاز الزامی است.");

        if (points == 0)
            throw new DomainException("مقدار امتیاز نمی‌تواند صفر باشد.");

        return new LoyaltyEntry
        {
            Id = LoyaltyEntryId.NewId(),
            UserId = userId,
            Reason = reason,
            Reference = reference.Trim(),
            Bucket = bucket,
            Points = points,
            OrderId = orderId,
            Note = note?.Trim(),
            CreatedAt = now,
            ExpiresAt = expiresAt
        };
    }
}

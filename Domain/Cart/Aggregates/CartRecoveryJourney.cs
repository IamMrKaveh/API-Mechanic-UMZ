using Domain.Cart.Enum;
using Domain.Cart.ValueObjects;
using Domain.Discount.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.Cart.Aggregates;

public sealed class CartRecoveryJourney : AggregateRoot<CartRecoveryJourneyId>
{
    private CartRecoveryJourney()
    { }

    public CartId CartId { get; private set; } = default!;
    public UserId UserId { get; private set; } = default!;
    public CartRecoveryJourneyStatus Status { get; private set; }
    public DateTime? NotifiedAt { get; private set; }
    public DateTime? SmsSentAt { get; private set; }
    public DateTime? SmsSkippedAt { get; private set; }
    public DateTime? DiscountIssuedAt { get; private set; }
    public DiscountCodeId? DiscountCodeId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static CartRecoveryJourney Create(CartId cartId, UserId userId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(cartId);
        ArgumentNullException.ThrowIfNull(userId);

        return new CartRecoveryJourney
        {
            Id = CartRecoveryJourneyId.NewId(),
            CartId = cartId,
            UserId = userId,
            Status = CartRecoveryJourneyStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public bool MarkNotified(DateTime now)
    {
        if (Status != CartRecoveryJourneyStatus.Active || NotifiedAt.HasValue)
            return false;

        NotifiedAt = now;
        UpdatedAt = now;
        IncrementVersion();
        return true;
    }

    public bool MarkSmsSent(DateTime now)
    {
        if (Status != CartRecoveryJourneyStatus.Active || SmsSentAt.HasValue || SmsSkippedAt.HasValue)
            return false;

        SmsSentAt = now;
        UpdatedAt = now;
        IncrementVersion();
        return true;
    }

    public bool SkipSms(DateTime now)
    {
        if (Status != CartRecoveryJourneyStatus.Active || SmsSentAt.HasValue || SmsSkippedAt.HasValue)
            return false;

        SmsSkippedAt = now;
        UpdatedAt = now;
        IncrementVersion();
        return true;
    }

    public bool MarkDiscountIssued(DiscountCodeId discountCodeId, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(discountCodeId);

        if (Status != CartRecoveryJourneyStatus.Active || DiscountIssuedAt.HasValue)
            return false;

        DiscountCodeId = discountCodeId;
        DiscountIssuedAt = now;
        UpdatedAt = now;
        IncrementVersion();
        return true;
    }

    public void Complete(DateTime now)
    {
        if (Status != CartRecoveryJourneyStatus.Active)
            return;

        Status = CartRecoveryJourneyStatus.Completed;
        UpdatedAt = now;
        IncrementVersion();
    }

    public void Cancel(DateTime now)
    {
        if (Status != CartRecoveryJourneyStatus.Active)
            return;

        Status = CartRecoveryJourneyStatus.Cancelled;
        UpdatedAt = now;
        IncrementVersion();
    }
}

using Domain.GiftCard.Enums;
using Domain.GiftCard.ValueObjects;
using Domain.Order.ValueObjects;
using Domain.Product.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.GiftCard.Aggregates;

public sealed class GiftCard : AggregateRoot<GiftCardId>
{
    private GiftCard()
    { }

    public string CodeHash { get; private set; } = string.Empty;
    public OrderId OrderId { get; private set; } = default!;
    public ProductId ProductId { get; private set; } = default!;
    public decimal Amount { get; private set; }
    public GiftCardStatus Status { get; private set; }
    public DateTime IssuedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public UserId? RedeemedByUserId { get; private set; }
    public DateTime? RedeemedAt { get; private set; }

    public bool IsExpired(DateTime now) => now >= ExpiresAt;

    public static GiftCard Issue(
        string codeHash,
        OrderId orderId,
        ProductId productId,
        decimal amount,
        DateTime now,
        DateTime expiresAt)
    {
        if (string.IsNullOrWhiteSpace(codeHash))
            throw new DomainException("هش کد کارت هدیه الزامی است.");
        if (amount <= 0)
            throw new DomainException("مبلغ کارت هدیه باید بزرگ‌تر از صفر باشد.");
        if (expiresAt <= now)
            throw new DomainException("تاریخ انقضای کارت هدیه نامعتبر است.");

        return new GiftCard
        {
            Id = GiftCardId.NewId(),
            CodeHash = codeHash,
            OrderId = orderId,
            ProductId = productId,
            Amount = amount,
            Status = GiftCardStatus.Issued,
            IssuedAt = now,
            ExpiresAt = expiresAt
        };
    }

    public void Redeem(UserId userId, DateTime now)
    {
        if (Status != GiftCardStatus.Issued || IsExpired(now))
            throw new DomainException("کد هدیه نامعتبر یا غیرقابل استفاده است.");

        Status = GiftCardStatus.Redeemed;
        RedeemedByUserId = userId;
        RedeemedAt = now;
    }

    public void Expire(DateTime now)
    {
        if (Status != GiftCardStatus.Issued || !IsExpired(now))
            return;

        Status = GiftCardStatus.Expired;
    }

    public void Void(DateTime now)
    {
        if (Status != GiftCardStatus.Issued)
            return;

        Status = GiftCardStatus.Voided;
    }
}

using Domain.Discount.Entities;
using Domain.Discount.Enums;
using Domain.Discount.Events;
using Domain.Discount.Exceptions;
using Domain.Discount.Results;
using Domain.Discount.ValueObjects;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.Discount.Aggregates;

public sealed class DiscountCode : AggregateRoot<DiscountCodeId>, ISoftDeletable
{
    private readonly List<DiscountRestriction> _restrictions = [];
    public IReadOnlyList<DiscountRestriction> Restrictions => _restrictions.AsReadOnly();

    private readonly List<DiscountUsageRecord> _usages = [];
    public IReadOnlyList<DiscountUsageRecord> Usages => _usages.AsReadOnly();

    private DiscountCode()
    { }

    public string Code { get; private set; } = default!;
    public DiscountValue Value { get; private set; } = default!;
    public Money? MaximumDiscountAmount { get; private set; }
    public int? UsageLimit { get; private set; }
    public int UsageCount { get; private set; }
    public DateTime? StartsAt { get; private set; }
    public DateTime? ExpiresAt { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public bool IsExpired(DateTime now) => ExpiresAt.HasValue && now > ExpiresAt.Value;
    public bool HasStarted(DateTime now) => !StartsAt.HasValue || now >= StartsAt.Value;
    public bool HasReachedUsageLimit => UsageLimit.HasValue && UsageCount >= UsageLimit.Value;
    public bool IsRedeemable(DateTime now) => IsActive && HasStarted(now) && !IsExpired(now) && !HasReachedUsageLimit;

    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedBy { get; private set; }

    public static DiscountCode Create(
        DiscountCodeId id,
        string code,
        DiscountValue value,
        DateTime now,
        Money? maximumDiscountAmount = null,
        int? usageLimit = null,
        DateTime? startsAt = null,
        DateTime? expiresAt = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("کد تخفیف الزامی است.");

        if (expiresAt.HasValue && startsAt.HasValue && expiresAt.Value <= startsAt.Value)
            throw new InvalidDiscountException("تاریخ انقضا باید بعد از تاریخ شروع باشد.");

        var discountCode = new DiscountCode
        {
            Id = id,
            Code = code.Trim().ToUpperInvariant(),
            Value = value,
            MaximumDiscountAmount = maximumDiscountAmount,
            UsageLimit = usageLimit,
            UsageCount = 0,
            StartsAt = startsAt,
            ExpiresAt = expiresAt,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        discountCode.RaiseDomainEvent(new DiscountCodeCreatedEvent(
            id, code, value.Type, value.Amount, usageLimit, expiresAt));
        return discountCode;
    }

    public void Update(
        DiscountValue discountValue,
        Money? maximumDiscountAmount,
        int? usageLimit,
        DateTime? startsAt,
        DateTime? expiresAt,
        DateTime now)
    {
        if (expiresAt.HasValue && startsAt.HasValue && expiresAt.Value <= startsAt.Value)
            throw new InvalidDiscountException("تاریخ انقضا باید بعد از تاریخ شروع باشد.");

        Value = discountValue;
        MaximumDiscountAmount = maximumDiscountAmount;
        UsageLimit = usageLimit;
        StartsAt = startsAt;
        ExpiresAt = expiresAt;
        UpdatedAt = now;
        IncrementVersion();
    }

    public DiscountValidation ValidateForApplication(Money orderAmount, DateTime now)
    {
        if (!IsActive)
            return DiscountValidation.Fail("کد تخفیف غیرفعال است.");

        if (!HasStarted(now))
            return DiscountValidation.Fail("کد تخفیف هنوز فعال نشده است.");

        if (IsExpired(now))
            return DiscountValidation.Fail("کد تخفیف منقضی شده است.");

        if (HasReachedUsageLimit)
            return DiscountValidation.Fail("سقف استفاده از کد تخفیف پر شده است.");

        foreach (var restriction in _restrictions)
        {
            if (restriction.RestrictionType == DiscountRestrictionType.MinimumOrderAmount)
            {
                if (decimal.TryParse(restriction.RestrictionValue, out var minAmount)
                    && orderAmount.Amount < minAmount)
                    return DiscountValidation.Fail(
                        $"حداقل مبلغ سفارش برای استفاده از این کد تخفیف {minAmount:N0} تومان است.");
            }
        }

        return DiscountValidation.Success();
    }

    public Money CalculateDiscount(Money orderAmount)
    {
        var discountedPrice = Value.Apply(orderAmount);
        var discountAmount = orderAmount.Subtract(discountedPrice);

        if (MaximumDiscountAmount is not null
            && discountAmount.IsGreaterThan(MaximumDiscountAmount))
            discountAmount = MaximumDiscountAmount;

        if (discountAmount.IsGreaterThan(orderAmount))
            discountAmount = orderAmount;

        return discountAmount;
    }

    public void AddRestriction(DiscountRestrictionType type, string value, DateTime? now = null)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidDiscountException("مقدار محدودیت کد تخفیف الزامی است.");

        var normalized = value.Trim();
        if (_restrictions.Any(r => r.RestrictionType == type &&
            string.Equals(r.RestrictionValue, normalized, StringComparison.OrdinalIgnoreCase)))
            return;

        _restrictions.Add(DiscountRestriction.Create(Id, type, normalized));
        UpdatedAt = now ?? DateTime.UtcNow;
        IncrementVersion();
    }

    public DiscountUsageRecord RecordUsage(UserId userId, OrderId orderId, Money discountedAmount, DateTime now)
    {
        if (!IsRedeemable(now))
            throw new DiscountCodeNotRedeemableException(Id, Code);

        UsageCount++;
        UpdatedAt = now;
        IncrementVersion();

        var usage = DiscountUsageRecord.Create(
            Id, Code, userId, orderId, discountedAmount.Amount, UsageCount, now);
        _usages.Add(usage);

        RaiseDomainEvent(new DiscountCodeAppliedEvent(
            Id, Code, userId, orderId, discountedAmount.Amount, UsageCount));
        return usage;
    }

    public void Activate(DateTime now)
    {
        if (IsActive) return;

        IsActive = true;
        UpdatedAt = now;
        IncrementVersion();
        RaiseDomainEvent(new DiscountCodeActivatedEvent(Id, Code));
    }

    public void Deactivate(DateTime now)
    {
        if (!IsActive) return;

        IsActive = false;
        UpdatedAt = now;
        IncrementVersion();
        RaiseDomainEvent(new DiscountCodeDeactivatedEvent(Id, Code));
    }
}
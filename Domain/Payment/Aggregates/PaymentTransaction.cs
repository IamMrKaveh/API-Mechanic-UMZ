using Domain.Order.ValueObjects;
using Domain.Payment.Events;
using Domain.Payment.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.Payment.Aggregates;

public sealed class PaymentTransaction : AggregateRoot<PaymentTransactionId>, IAuditable
{
    public PaymentAuthority Authority { get; private set; } = null!;
    public PaymentGateway Gateway { get; private set; } = null!;
    public Money Amount { get; private set; } = null!;
    public PaymentStatus Status { get; private set; } = null!;
    public long? RefId { get; private set; }
    public decimal Fee { get; private set; }
    public string? ErrorMessage { get; private set; }
    public string? Description { get; private set; }
    public bool IsVerificationInProgress { get; private set; }
    public DateTime? VerifiedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public Order.Aggregates.Order Order { get; private set; } = default!;
    public OrderId OrderId { get; private set; } = default!;
    public User.Aggregates.User User { get; private set; } = default!;
    public UserId UserId { get; private set; } = default!;

    private const int DefaultExpiryMinutes = 20;
    private const int MaxExpiryMinutes = 60;
    private const int MaxDescriptionLength = 500;

    private PaymentTransaction()
    { }

    private PaymentTransaction(
        PaymentTransactionId id,
        OrderId orderId,
        UserId userId,
        PaymentAuthority authority,
        Money amount,
        PaymentGateway gateway,
        string? description,
        int expiryMinutes,
        DateTime now) : base(id)
    {
        OrderId = orderId;
        UserId = userId;
        Authority = authority;
        Amount = amount;
        Gateway = gateway;
        Status = PaymentStatus.Pending;
        Description = description?.Trim();
        ExpiresAt = now.AddMinutes(expiryMinutes);
        CreatedAt = now;
        IsVerificationInProgress = false;
    }

    public static PaymentTransaction Initiate(
        OrderId orderId,
        UserId userId,
        string authority,
        decimal amount,
        string gateway,
        DateTime now,
        string? description = null,
        int expiryMinutes = DefaultExpiryMinutes)
    {
        ArgumentNullException.ThrowIfNull(orderId);
        Guard.Against.Null(userId, nameof(userId));
        ValidateAmount(amount);
        ValidateDescription(description);
        ValidateExpiryMinutes(expiryMinutes);

        var authorityVo = PaymentAuthority.Create(authority);
        var gatewayVo = PaymentGateway.FromString(gateway);

        var transaction = new PaymentTransaction(
            PaymentTransactionId.NewId(),
            orderId,
            userId,
            authorityVo,
            Money.FromDecimal(amount),
            gatewayVo,
            description,
            expiryMinutes,
            now);

        transaction.RaiseDomainEvent(new PaymentInitiatedEvent(transaction.Id, orderId, amount));

        return transaction;
    }

    public static PaymentTransaction InitiateWithId(
        PaymentTransactionId id,
        OrderId orderId,
        UserId userId,
        string authority,
        decimal amount,
        string gateway,
        DateTime now,
        string? description = null,
        int expiryMinutes = DefaultExpiryMinutes)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(orderId);
        Guard.Against.Null(userId, nameof(userId));
        ValidateAmount(amount);
        ValidateDescription(description);
        ValidateExpiryMinutes(expiryMinutes);

        var authorityVo = PaymentAuthority.Create(authority);
        var gatewayVo = PaymentGateway.FromString(gateway);

        var transaction = new PaymentTransaction(
            id,
            orderId,
            userId,
            authorityVo,
            Money.FromDecimal(amount),
            gatewayVo,
            description,
            expiryMinutes,
            now);

        transaction.RaiseDomainEvent(new PaymentInitiatedEvent(transaction.Id, orderId, amount));

        return transaction;
    }

    public void MarkAsSuccess(long refId, DateTime now, decimal fee = 0)
    {
        EnsureCanSucceed(now);
        ValidateRefId(refId);
        ValidateFee(fee);

        Status = PaymentStatus.Success;
        RefId = refId;
        Fee = fee;
        VerifiedAt = now;
        UpdatedAt = now;
        IsVerificationInProgress = false;

        RaiseDomainEvent(new PaymentSucceededEvent(Id, OrderId, refId, UserId, Amount, Gateway));
    }

    public void MarkAsFailed(DateTime now, string? errorMessage = null)
    {
        EnsureCanFail();

        Status = PaymentStatus.Failed;
        ErrorMessage = errorMessage ?? "خطای نامشخص";
        UpdatedAt = now;
        IsVerificationInProgress = false;

        RaiseDomainEvent(new PaymentFailedEvent(Id, OrderId, ErrorMessage));
    }

    public void MarkAsNeedsManualReview(DateTime now, string reason)
    {
        if (IsVerificationInProgress && Status == PaymentStatus.Pending)
        {
            ErrorMessage = reason;
            UpdatedAt = now;
            return;
        }

        if (Status != PaymentStatus.Pending
            && Status != PaymentStatus.Processing
            && Status != PaymentStatus.Failed)
        {
            throw new DomainException("فقط تراکنش معلق یا ناموفق می‌تواند برای بازبینی دستی علامت‌گذاری شود.");
        }

        Status = PaymentStatus.Pending;
        IsVerificationInProgress = true;
        ErrorMessage = reason;
        UpdatedAt = now;
        RaiseDomainEvent(new PaymentManualReviewRequiredEvent(Id, OrderId, reason));
    }

    public void Expire(DateTime now)
    {
        if (!CanExpire()) return;

        Status = PaymentStatus.Expired;
        UpdatedAt = now;
        IsVerificationInProgress = false;

        RaiseDomainEvent(new PaymentExpiredEvent(Id, OrderId, Amount.Amount, Authority));
    }

    public void Refund(DateTime now, string? reason = null)
    {
        EnsureCanRefund();

        Status = PaymentStatus.Refunded;
        ErrorMessage = reason ?? "بازگشت وجه";
        UpdatedAt = now;

        RaiseDomainEvent(new PaymentRefundedEvent(Id, OrderId, UserId, Amount, ErrorMessage, Gateway));
    }

    public bool IsExpired(DateTime now) => now > ExpiresAt && Status == PaymentStatus.Pending;

    public bool IsSuccessful() => Status == PaymentStatus.Success;

    public bool IsPending() => Status == PaymentStatus.Pending;

    public bool IsRefunded() => Status == PaymentStatus.Refunded;

    public bool CanBeVerified(DateTime now) =>
        (Status == PaymentStatus.Pending || Status == PaymentStatus.Processing)
        && !IsVerificationInProgress
        && !IsExpired(now);

    public bool CanExpire() => Status == PaymentStatus.Pending || Status == PaymentStatus.Processing;

    private void EnsureCanSucceed(DateTime now)
    {
        if (Status == PaymentStatus.Success)
            throw new Exceptions.PaymentAlreadyVerifiedException(Id.Value, RefId ?? 0);

        if (Status == PaymentStatus.Failed)
            throw new DomainException("امکان تأیید تراکنش ناموفق وجود ندارد.");

        if (Status == PaymentStatus.Expired)
            throw new Exceptions.PaymentExpiredException(Authority, ExpiresAt);
    }

    private void EnsureCanFail()
    {
        if (Status == PaymentStatus.Success)
            throw new DomainException("امکان تغییر وضعیت تراکنش موفق وجود ندارد.");
    }

    private void EnsureCanRefund()
    {
        if (Status != PaymentStatus.Success)
            throw new DomainException("فقط تراکنش‌های موفق قابل بازگشت هستند.");
    }

    private static void ValidateAmount(decimal amount)
    {
        if (amount <= 0)
            throw new Exceptions.InvalidPaymentAmountException(0, amount);
    }

    private static void ValidateDescription(string? description)
    {
        if (!string.IsNullOrEmpty(description) && description.Length > MaxDescriptionLength)
            throw new DomainException($"توضیحات نمی‌تواند بیش از {MaxDescriptionLength} کاراکتر باشد.");
    }

    private static void ValidateExpiryMinutes(int expiryMinutes)
    {
        if (expiryMinutes <= 0)
            throw new DomainException("مدت انقضا باید بزرگتر از صفر باشد.");

        if (expiryMinutes > MaxExpiryMinutes)
            throw new DomainException($"مدت انقضا نمی‌تواند بیش از {MaxExpiryMinutes} دقیقه باشد.");
    }

    private static void ValidateRefId(long refId)
    {
        if (refId <= 0)
            throw new DomainException("کد پیگیری نامعتبر است.");
    }

    private static void ValidateFee(decimal fee)
    {
        if (fee < 0)
            throw new DomainException("کارمزد نمی‌تواند منفی باشد.");
    }
}

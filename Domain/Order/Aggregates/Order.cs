using Domain.Discount.Aggregates;
using Domain.Discount.ValueObjects;
using Domain.Order.Entities;
using Domain.Order.Events;
using Domain.Order.Exceptions;
using Domain.Order.ValueObjects;
using Domain.Payment.Aggregates;
using Domain.Payment.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.Order.Aggregates;

public sealed class Order : AggregateRoot<OrderId>
{
    public const string CheckoutPaymentFailureCancellationReason =
        "Checkout payment initiation failed; retry with the same idempotency key is allowed.";

    public OrderNumber OrderNumber { get; private init; } = null!;
    public OrderStatusValue Status { get; private set; } = null!;
    public ReceiverInfo ReceiverInfo { get; private set; } = null!;
    public DeliveryAddress DeliveryAddress { get; private set; } = null!;
    public Money SubTotal { get; private set; } = null!;
    public Money ShippingCost { get; private set; } = null!;
    public Money DiscountAmount { get; private set; } = null!;
    public Money FinalAmount { get; private set; } = null!;
    public Guid IdempotencyKey { get; private init; }
    public string? CancellationReason { get; private set; }
    public string? IpHash { get; private set; }
    public string? UserAgentHash { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime CreatedAt { get; private init; }
    public DateTime? UpdatedAt { get; private set; }
    public DateTime? DeliveredAt { get; private set; }

    public UserId UserId { get; private init; } = default!;
    public User.Aggregates.User User { get; private init; } = default!;
    public DiscountCodeId? AppliedDiscountCodeId { get; private set; }
    public DiscountCode? AppliedDiscountCode { get; private set; }
    public PaymentTransactionId? PaymentTransactionId { get; private set; }
    public PaymentTransaction? PaymentTransaction { get; private set; }
    public PaymentMethodId? PaymentMethodId { get; private set; }
    public PaymentMethod? PaymentMethod { get; private set; }

    private readonly List<OrderItem> _orderItems = [];
    public IReadOnlyCollection<OrderItem> OrderItems => _orderItems.AsReadOnly();

    public bool IsPaid => Status.IsPaid;
    public bool IsCancelled => Status == OrderStatusValue.Cancelled;
    public bool IsDelivered => Status == OrderStatusValue.Delivered;
    public bool IsShipped => Status == OrderStatusValue.Shipped;

    private Order()
    { }

    private Order(
        OrderId id,
        UserId userId,
        OrderNumber orderNumber,
        ReceiverInfo receiverInfo,
        DeliveryAddress deliveryAddress,
        Money shippingCost,
        Money discountAmount,
        DiscountCodeId? appliedDiscountCodeId,
        IEnumerable<OrderItemSnapshot> itemSnapshots,
        Guid idempotencyKey) : base(id)
    {
        UserId = userId;
        OrderNumber = orderNumber;
        ReceiverInfo = receiverInfo;
        DeliveryAddress = deliveryAddress;
        ShippingCost = shippingCost;
        DiscountAmount = discountAmount;
        AppliedDiscountCodeId = appliedDiscountCodeId;
        IdempotencyKey = idempotencyKey;
        Status = OrderStatusValue.Created;
        CreatedAt = TruncateToMicroseconds(DateTime.UtcNow);

        foreach (var snapshot in itemSnapshots)
            _orderItems.Add(OrderItem.FromSnapshot(id, snapshot));

        RecalculateTotals();

        RaiseDomainEvent(new OrderCreatedEvent(
            id, userId, orderNumber, FinalAmount.Amount, FinalAmount.Currency,
            _orderItems.Count, idempotencyKey));
    }

    public static Order Place(
    OrderId orderId,
    UserId userId,
    ReceiverInfo receiverInfo,
    DeliveryAddress deliveryAddress,
    Money shippingCost,
    Money discountAmount,
    DiscountCodeId? appliedDiscountCodeId,
    IEnumerable<OrderItemSnapshot> itemSnapshots,
    Guid idempotencyKey,
    DateOnly orderDate,
    PaymentMethodId? paymentMethodId = null)
    {
        var snapshots = itemSnapshots.ToList();
        if (snapshots.Count == 0)
            throw new EmptyOrderException();

        ArgumentNullException.ThrowIfNull(userId);
        if (idempotencyKey == Guid.Empty)
            throw new ArgumentException("Idempotency key cannot be empty.", nameof(idempotencyKey));

        var order = new Order(
            orderId, userId, OrderNumber.Generate(orderDate),
            receiverInfo, deliveryAddress, shippingCost, discountAmount,
            appliedDiscountCodeId, snapshots, idempotencyKey);

        if (paymentMethodId is not null)
            order.PaymentMethodId = paymentMethodId;

        return order;
    }

    public void AssignPaymentMethod(PaymentMethodId paymentMethodId)
    {
        Guard.Against.Null(paymentMethodId, nameof(paymentMethodId));
        if (IsPaid)
            throw new DomainException("امکان تغییر روش پرداخت سفارش پرداخت‌شده وجود ندارد.");
        PaymentMethodId = paymentMethodId;
        UpdatedAt = TruncateToMicroseconds(DateTime.UtcNow);
    }

    public void MoveToPending()
    {
        if (Status == OrderStatusValue.Pending) return;
        TransitionTo(OrderStatusValue.Pending);
    }

    public void RecordRiskSignals(string? ipHash, string? userAgentHash)
    {
        IpHash = NormalizeHash(ipHash);
        UserAgentHash = NormalizeHash(userAgentHash);
        UpdatedAt = TruncateToMicroseconds(DateTime.UtcNow);
    }

    private static string? NormalizeHash(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        if (trimmed.Length > 64)
            throw new DomainException("طول هش سیگنال ریسک نباید بیشتر از ۶۴ نویسه باشد.");

        return trimmed;
    }

    public void MarkAsPaid(PaymentTransactionId paymentTransactionId)
    {
        ArgumentNullException.ThrowIfNull(paymentTransactionId);
        TransitionTo(OrderStatusValue.Paid);
        PaymentTransactionId = paymentTransactionId;
        UpdatedAt = TruncateToMicroseconds(DateTime.UtcNow);

        RaiseDomainEvent(new OrderPaidEvent(
            Id, OrderNumber, UserId, paymentTransactionId,
            FinalAmount.Amount, FinalAmount.Currency));
    }

    public void StartProcessing() => TransitionTo(OrderStatusValue.Processing);

    public void MarkAsShipped() => TransitionTo(OrderStatusValue.Shipped);

    public void MarkAsDelivered()
    {
        TransitionTo(OrderStatusValue.Delivered);
        DeliveredAt = TruncateToMicroseconds(DateTime.UtcNow);
    }

    public void Cancel(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Cancellation reason cannot be empty.", nameof(reason));
        if (!CanBeCancelled())
            throw new OrderCancellationNotAllowedException(Status);

        var wasPaid = IsPaid;
        TransitionTo(OrderStatusValue.Cancelled);
        CancellationReason = reason;

        RaiseDomainEvent(new OrderCancelledEvent(Id, OrderNumber, UserId, reason, wasPaid));
    }

    public void RetryPaymentAfterCheckoutFailure()
    {
        if (Status != OrderStatusValue.Cancelled ||
            !string.Equals(CancellationReason, CheckoutPaymentFailureCancellationReason, StringComparison.Ordinal))
        {
            throw new InvalidOrderTransitionException(Status, OrderStatusValue.Pending);
        }

        var previous = Status;
        Status = OrderStatusValue.Pending;
        CancellationReason = null;
        UpdatedAt = TruncateToMicroseconds(DateTime.UtcNow);
        RaiseDomainEvent(new OrderStatusChangedEvent(Id, OrderNumber, UserId, previous, Status));
    }

    public void Expire(OrderStatusValue orderStatusValue)
    {
        if (IsPaid)
            throw new InvalidOrderTransitionException(Status, orderStatusValue);
        TransitionTo(OrderStatusValue.Expired);
    }

    public void Refund() => TransitionTo(OrderStatusValue.Refunded);

    public void MarkAsReturned() => TransitionTo(OrderStatusValue.Returned);

    private void TransitionTo(OrderStatusValue next)
    {
        if (!Status.CanTransitionTo(next))
            throw new InvalidOrderTransitionException(Status, next);

        var previous = Status;
        Status = next;
        UpdatedAt = TruncateToMicroseconds(DateTime.UtcNow);

        RaiseDomainEvent(new OrderStatusChangedEvent(Id, OrderNumber, UserId, previous, next));
    }

    private void RecalculateTotals()
    {
        SubTotal = _orderItems.Aggregate(Money.Zero(), (acc, item) => acc.Add(item.TotalPrice));
        var beforeDiscount = SubTotal.Add(ShippingCost);
        FinalAmount = beforeDiscount.IsGreaterThan(DiscountAmount)
            ? beforeDiscount.Subtract(DiscountAmount)
            : Money.Zero(SubTotal.Currency);
    }

    public bool CanBeCancelled() => Status.CanBeCancelled();

    public bool CanBeModified() => Status.CanBeEdited();

    /// <summary>
    /// Removes a line item from an order that has not been paid yet.
    /// An order always keeps at least one item, and the totals are recalculated so
    /// that the removed value is no longer part of the amount due.
    /// </summary>
    public void RemoveItem(OrderItemId orderItemId)
    {
        ArgumentNullException.ThrowIfNull(orderItemId);

        if (!CanBeModified())
            throw new InvalidOrderTransitionException(Status, Status);

        var item = _orderItems.FirstOrDefault(i => i.Id == orderItemId)
            ?? throw new OrderItemNotFoundException(orderItemId);

        if (_orderItems.Count == 1)
            throw new EmptyOrderException();

        _orderItems.Remove(item);
        RecalculateTotals();
        UpdatedAt = TruncateToMicroseconds(DateTime.UtcNow);

        RaiseDomainEvent(new OrderItemRemovedEvent(
            Id, OrderNumber, UserId, orderItemId, item.TotalPrice.Amount));
    }


    public void MarkAsDeleted()
    {
        IsDeleted = true;
        UpdatedAt = TruncateToMicroseconds(DateTime.UtcNow);
    }

    private static DateTime TruncateToMicroseconds(DateTime value)
        => new(value.Ticks - (value.Ticks % TimeSpan.TicksPerMicrosecond), value.Kind);
}

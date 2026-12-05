using Domain.Inventory.Enums;
using Domain.Inventory.ValueObjects;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Domain.Inventory.Entities;

public sealed class StockLedgerEntry : Entity<StockLedgerEntryId>, IAuditable
{
    public Variant.Aggregates.ProductVariant ProductVariant { get; private set; } = default!;
    public VariantId VariantId { get; private set; } = default!;

    public Aggregates.Warehouse Warehouse { get; private set; } = default!;
    public WarehouseId? WarehouseId { get; private set; }

    public Order.Entities.OrderItem? OrderItem { get; private set; }
    public OrderItemId? OrderItemId { get; private set; }

    public User.Aggregates.User? User { get; private set; }
    public UserId? UserId { get; private set; }

    public StockEventType EventType { get; private set; }
    public string EventTypeName => EventType.ToString();
    public int QuantityDelta { get; private set; }
    public int BalanceAfter { get; private set; }
    public decimal UnitCost { get; private set; }
    public string? ReferenceNumber { get; private set; }
    public string? CorrelationId { get; private set; }
    public string? Note { get; private set; }
    public string IdempotencyKey { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private StockLedgerEntry()
    { }

    public static StockLedgerEntry StockIn(
        VariantId variantId,
        int quantity,
        int balanceAfter,
        decimal unitCost,
        DateTime now,
        string? referenceNumber = null,
        string? note = null,
        WarehouseId? warehouseId = null,
        UserId? userId = null)
    {
        Guard.Against.NegativeOrZero(quantity, nameof(quantity));
        return Create(variantId, StockEventType.StockIn, quantity, balanceAfter,
            unitCost, referenceNumber, note, warehouseId, userId, now);
    }

    public static StockLedgerEntry Reserve(
        VariantId variantId,
        int quantity,
        int balanceAfter,
        string referenceNumber,
        DateTime now,
        string? correlationId = null,
        WarehouseId? warehouseId = null,
        UserId? userId = null,
        OrderItemId? orderItemId = null)
    {
        Guard.Against.NegativeOrZero(quantity, nameof(quantity));
        var entry = Create(variantId, StockEventType.Reservation, -quantity, balanceAfter,
            0, referenceNumber, null, warehouseId, userId, now);
        entry.CorrelationId = correlationId;
        entry.OrderItemId = orderItemId;
        return entry;
    }

    public static StockLedgerEntry ReleaseReservation(
        VariantId variantId,
        int quantity,
        int balanceAfter,
        string referenceNumber,
        DateTime now,
        string? reason = null,
        WarehouseId? warehouseId = null)
    {
        Guard.Against.NegativeOrZero(quantity, nameof(quantity));
        return Create(variantId, StockEventType.ReservationRelease, quantity, balanceAfter,
            0, referenceNumber, reason, warehouseId, now: now);
    }

    public static StockLedgerEntry CommitReservation(
        VariantId variantId,
        int quantity,
        int balanceAfter,
        string referenceNumber,
        DateTime now,
        OrderItemId? orderItemId = null,
        WarehouseId? warehouseId = null)
    {
        Guard.Against.NegativeOrZero(quantity, nameof(quantity));
        var entry = Create(variantId, StockEventType.ReservationCommit, -quantity, balanceAfter,
            0, referenceNumber, null, warehouseId, now: now);
        entry.OrderItemId = orderItemId;
        return entry;
    }

    public static StockLedgerEntry ReservationReviewRequired(
        VariantId variantId,
        int balanceAfter,
        string referenceNumber,
        DateTime now,
        string reason)
        => Create(variantId, StockEventType.ReservationReviewRequired, 0, balanceAfter,
            0, referenceNumber, reason, null, now: now);

    public static StockLedgerEntry Adjustment(
        VariantId variantId,
        int delta,
        int balanceAfter,
        string reason,
        DateTime now,
        UserId? userId = null,
        WarehouseId? warehouseId = null)
    {
        return Create(variantId, StockEventType.Adjustment, delta, balanceAfter,
            0, null, reason, warehouseId, userId, now);
    }

    private static StockLedgerEntry Create(
        VariantId variantId,
        StockEventType eventType,
        int quantityDelta,
        int balanceAfter,
        decimal unitCost,
        string? referenceNumber,
        string? note,
        WarehouseId? warehouseId = null,
        UserId? userId = null,
        DateTime now = default)
    {
        if (balanceAfter < 0)
            throw new DomainException("موجودی پس از این رویداد نمی‌تواند منفی باشد.");

        return new StockLedgerEntry
        {
            Id = StockLedgerEntryId.NewId(),
            VariantId = variantId,
            WarehouseId = warehouseId,
            UserId = userId,
            EventType = eventType,
            QuantityDelta = quantityDelta,
            BalanceAfter = balanceAfter,
            UnitCost = unitCost,
            ReferenceNumber = referenceNumber,
            Note = note,
            IdempotencyKey =
                $"{variantId}:{eventType}:{referenceNumber ?? Guid.NewGuid().ToString("N")}",
            CreatedAt = TruncateToMicroseconds(now)
        };
    }

    private static DateTime TruncateToMicroseconds(DateTime value)
    {
        var kind = value.Kind == DateTimeKind.Unspecified ? DateTimeKind.Utc : value.Kind;
        var utc = kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
        var truncatedTicks = utc.Ticks - (utc.Ticks % 10L);
        return new DateTime(truncatedTicks, DateTimeKind.Utc);
    }
}

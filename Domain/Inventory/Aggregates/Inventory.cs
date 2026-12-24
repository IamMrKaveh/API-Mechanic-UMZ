using Domain.Inventory.Entities;
using Domain.Inventory.Enums;
using Domain.Inventory.Events;
using Domain.Inventory.ValueObjects;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Domain.Inventory.Aggregates;

public sealed class Inventory : AggregateRoot<InventoryId>, ISoftDeletable
{
    private Inventory()
    { }

    public StockQuantity StockQuantity { get; private set; } = default!;
    public bool IsUnlimited { get; private set; }
    public StockQuantity ReservedQuantity { get; private set; } = default!;
    public int LowStockThreshold { get; private set; } = 5;
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public VariantId VariantId { get; private set; } = default!;
    public Variant.Aggregates.ProductVariant Variant { get; private set; } = default!;
    private readonly List<StockLedgerEntry> _ledgerEntries = [];
    public IReadOnlyCollection<StockLedgerEntry> LedgerEntries => _ledgerEntries.AsReadOnly();

    public int AvailableQuantity => IsUnlimited ? int.MaxValue : StockQuantity - ReservedQuantity;

    public bool IsInStock => IsUnlimited || AvailableQuantity > 0;
    public bool IsOutOfStock => !IsUnlimited && AvailableQuantity <= 0;

    public bool IsLowStock =>
        !IsUnlimited && AvailableQuantity > 0 && AvailableQuantity <= LowStockThreshold;

    public static Inventory Create(
        VariantId variantId,
        DateTime now,
        int initialStock = 0,
        bool isUnlimited = false,
        int lowStockThreshold = 5,
        UserId? createdBy = null)
    {
        Guard.Against.Null(variantId, nameof(variantId));
        if (initialStock < 0)
            throw new DomainException("موجودی اولیه نمی‌تواند منفی باشد.");
        if (lowStockThreshold < 0)
            throw new DomainException("آستانه کمبود موجودی نمی‌تواند منفی باشد.");

        var inventory = new Inventory
        {
            Id = InventoryId.NewId(),
            VariantId = variantId,
            StockQuantity = StockQuantity.Create(initialStock),
            ReservedQuantity = StockQuantity.Create(0),
            IsUnlimited = isUnlimited,
            LowStockThreshold = lowStockThreshold,
            CreatedAt = now,
            UpdatedAt = now
        };

        if (initialStock > 0 && !isUnlimited)
        {
            var entry = StockLedgerEntry.StockIn(
                variantId,
                initialStock,
                StockQuantity.Create(initialStock),
                0,
                now,
                null,
                "ایجاد موجودی اولیه برای واریانت",
                userId: createdBy);
            inventory._ledgerEntries.Add(entry);
        }

        inventory.RaiseDomainEvent(new InventoryCreatedEvent(inventory.Id, variantId, initialStock, isUnlimited));
        return inventory;
    }

    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedBy { get; private set; }

    public ServiceResult IncreaseStock(
        int quantity,
        string reason,
        DateTime now,
        UserId? userId = null,
        string? referenceNumber = null,
        WarehouseId? warehouseId = null)
    {
        if (quantity <= 0) return ServiceResult.Failure(new Error("Inventory.InvalidQuantity", "مقدار باید بزرگتر از صفر باشد."));

        var currentStock = StockQuantity.Create(StockQuantity);
        StockQuantity = currentStock.Add(quantity);

        IsUnlimited = false;
        UpdatedAt = now;
        IncrementVersion();

        var entry = StockLedgerEntry.StockIn(
            VariantId, quantity, StockQuantity, 0, now, referenceNumber, reason, warehouseId, userId: userId);

        _ledgerEntries.Add(entry);
        RaiseDomainEvent(new StockIncreasedEvent(Id, VariantId, quantity, StockQuantity, reason));

        return ServiceResult.Success();
    }

    public ServiceResult DecreaseStock(
        int quantity,
        string reason,
        DateTime now,
        UserId? userId = null,
        string? referenceNumber = null)
    {
        if (quantity <= 0) return ServiceResult.Failure(new Error("Inventory.InvalidQuantity", "مقدار باید بزرگتر از صفر باشد."));

        if (!IsUnlimited)
        {
            var currentStock = StockQuantity.Create(StockQuantity);
            var subtractResult = currentStock.TrySubtract(quantity);
            if (subtractResult.IsFailure) return ServiceResult.Failure(subtractResult.Error);

            StockQuantity = subtractResult.Value;
        }

        UpdatedAt = now;
        IncrementVersion();

        var entry = StockLedgerEntry.Adjustment(
            VariantId, -quantity, IsUnlimited ? 0 : StockQuantity, reason, now, userId);

        _ledgerEntries.Add(entry);
        RaiseDomainEvent(
            new StockDecreasedEvent(Id, VariantId, quantity, IsUnlimited ? -1 : StockQuantity, reason));

        return ServiceResult.Success();
    }

    public void SetUnlimited(DateTime now)
    {
        IsUnlimited = true;
        UpdatedAt = now;
        IncrementVersion();
        RaiseDomainEvent(new StockSetUnlimitedEvent(Id, VariantId));
    }

    public void SetLowStockThreshold(int threshold, DateTime now)
    {
        if (threshold < 0)
            throw new DomainException("آستانه کمبود موجودی نمی‌تواند منفی باشد.");
        LowStockThreshold = threshold;
        UpdatedAt = now;
        IncrementVersion();
    }

    public ServiceResult ReserveStock(
        StockQuantity quantity,
        string referenceNumber,
        DateTime now,
        OrderItemId? orderItemId = null,
        UserId? userId = null,
        string? correlationId = null)
    {
        if (quantity <= 0) return ServiceResult.Failure(new Error("Inventory.InvalidQuantity", "مقدار باید بزرگتر از صفر باشد."));

        if (!IsUnlimited)
        {
            var available = StockQuantity.Create(AvailableQuantity);
            var reserveResult = available.TrySubtract(quantity);

            if (reserveResult.IsFailure) return ServiceResult.Failure(reserveResult.Error);

            ReservedQuantity = ReservedQuantity.Add(quantity);
        }

        UpdatedAt = now;
        IncrementVersion();

        var entry = StockLedgerEntry.Reserve(
            VariantId, quantity, IsUnlimited ? 0 : AvailableQuantity,
            referenceNumber, now, correlationId, userId: userId, orderItemId: orderItemId);

        _ledgerEntries.Add(entry);
        RaiseDomainEvent(new StockReservedEvent(Id, VariantId, quantity, ReservedQuantity));

        return ServiceResult.Success();
    }

    public ServiceResult ReleaseReservation(StockQuantity quantity, string referenceNumber, DateTime now, string? reason = null)
    {
        if (quantity <= 0)
            return ServiceResult.Failure(new Error("Inventory.InvalidQuantity", "مقدار باید بزرگتر از صفر باشد."));

        var remaining = GetOutstandingReservationQuantity(referenceNumber);
        var actualRelease = Math.Min(quantity.Value, remaining);
        if (actualRelease == 0)
            return ServiceResult.Success();

        if (!IsUnlimited && actualRelease > ReservedQuantity.Value)
        {
            return ServiceResult.Failure(new Error(
                "Inventory.ReservationMismatch",
                "باقی‌مانده‌ی رزرو این مرجع با کل رزرو واریانت سازگار نیست؛ آزادسازی رزرو سفارش دیگر مجاز نیست."));
        }

        if (!IsUnlimited)
            ReservedQuantity = ReservedQuantity.Subtract(actualRelease);

        UpdatedAt = now;
        IncrementVersion();

        var entry = StockLedgerEntry.ReleaseReservation(
            VariantId, actualRelease, IsUnlimited ? 0 : AvailableQuantity, referenceNumber, now, reason);

        _ledgerEntries.Add(entry);
        RaiseDomainEvent(
            new StockReservationReleasedEvent(Id, VariantId, actualRelease, ReservedQuantity));

        return ServiceResult.Success();
    }

    public ServiceResult ConfirmReservation(
        StockQuantity quantity,
        string referenceNumber,
        DateTime now,
        OrderItemId? orderItemId = null)
    {
        if (quantity <= 0) return ServiceResult.Failure(new Error("Inventory.InvalidQuantity", "مقدار باید بزرگتر از صفر باشد."));

        // Committing the same reservation twice must not take the stock out a
        // second time. The step is retried whenever the outbox republishes it,
        // so it has to be idempotent on its own.
        if (IsAlreadyCommitted(referenceNumber, orderItemId))
            return ServiceResult.Success();

        var remaining = GetOutstandingReservationQuantity(referenceNumber);
        if (remaining < quantity.Value)
        {
            return ServiceResult.Failure(new Error(
                "Inventory.InsufficientReservation",
                $"باقی‌مانده‌ی رزرو این مرجع کافی نیست. باقی‌مانده: {remaining}، درخواستی: {quantity.Value}"));
        }

        if (!IsUnlimited)
        {
            ReservedQuantity = ReservedQuantity.Subtract(quantity.Value);
            StockQuantity = StockQuantity.Subtract(quantity.Value);
        }

        UpdatedAt = now;
        IncrementVersion();

        var entry = StockLedgerEntry.CommitReservation(
            VariantId, quantity, IsUnlimited ? 0 : StockQuantity, referenceNumber, now, orderItemId);

        _ledgerEntries.Add(entry);
        RaiseDomainEvent(new StockCommittedEvent(Id, VariantId, orderItemId, quantity));

        return ServiceResult.Success();
    }

    public void MarkReservationReviewRequired(string referenceNumber, DateTime now, string reason)
    {
        if (_ledgerEntries.Any(entry =>
            entry.EventType == StockEventType.ReservationReviewRequired
            && string.Equals(entry.ReferenceNumber, referenceNumber, StringComparison.Ordinal)))
        {
            return;
        }

        UpdatedAt = now;
        IncrementVersion();
        _ledgerEntries.Add(StockLedgerEntry.ReservationReviewRequired(
            VariantId, IsUnlimited ? 0 : AvailableQuantity, referenceNumber, now, reason));
    }

    public int GetOutstandingReservationQuantity(string referenceNumber)
    {
        var reserved = _ledgerEntries
            .Where(entry => entry.EventType == StockEventType.Reservation
                && string.Equals(entry.ReferenceNumber, referenceNumber, StringComparison.Ordinal))
            .Sum(entry => Math.Abs(entry.QuantityDelta));
        var released = _ledgerEntries
            .Where(entry => entry.EventType == StockEventType.ReservationRelease
                && string.Equals(entry.ReferenceNumber, referenceNumber, StringComparison.Ordinal))
            .Sum(entry => Math.Abs(entry.QuantityDelta));
        var committed = _ledgerEntries
            .Where(entry => entry.EventType == StockEventType.ReservationCommit
                && string.Equals(entry.ReferenceNumber, referenceNumber, StringComparison.Ordinal))
            .Sum(entry => Math.Abs(entry.QuantityDelta));

        return Math.Max(0, reserved - released - committed);
    }

    /// <summary>
    /// True when this reservation was already turned into a stock movement, which
    /// is the case when the ledger already holds a commit for the order line or
    /// for the reference of the order.
    /// </summary>
    private bool IsAlreadyCommitted(string referenceNumber, OrderItemId? orderItemId)
        => _ledgerEntries.Any(entry =>
            entry.EventType == StockEventType.ReservationCommit
            && (orderItemId is not null
                ? entry.OrderItemId == orderItemId
                : string.Equals(entry.ReferenceNumber, referenceNumber, StringComparison.Ordinal)));

    public ServiceResult ReverseStockChange(
        string idempotencyKey,
        string reason,
        UserId userId,
        DateTime now)
    {
        if (IsUnlimited) return ServiceResult.Failure(new Error("Inventory.NotApplicable", "امکان برگشت تراکنش برای واریانت نامحدود وجود ندارد."));

        var originalEntry = _ledgerEntries.FirstOrDefault(e => e.IdempotencyKey == idempotencyKey);
        if (originalEntry == null) return ServiceResult.Failure(new Error("Inventory.NotFound", "تراکنش مورد نظر یافت نشد."));

        var reversalDelta = -originalEntry.QuantityDelta;
        var currentStock = StockQuantity.Create(StockQuantity);

        if (reversalDelta < 0)
        {
            var subtractResult = currentStock.TrySubtract(Math.Abs(reversalDelta));
            if (subtractResult.IsFailure) return ServiceResult.Failure(subtractResult.Error);
            StockQuantity = subtractResult.Value;
        }
        else
        {
            StockQuantity = currentStock.Add(reversalDelta);
        }

        UpdatedAt = now;
        IncrementVersion();

        var entry = StockLedgerEntry.Adjustment(
            VariantId, reversalDelta, StockQuantity,
            $"برگشت تراکنش: {reason}", now, userId);

        _ledgerEntries.Add(entry);
        RaiseDomainEvent(new StockAdjustedEvent(Id, VariantId, StockQuantity, reversalDelta, reason));

        return ServiceResult.Success();
    }

    public ServiceResult ReturnStock(
        StockQuantity quantity,
        string reason,
        DateTime now,
        UserId? userId = null)
    {
        if (quantity <= 0) return ServiceResult.Failure(new Error("Inventory.InvalidQuantity", "مقدار باید بزرگتر از صفر باشد."));
        if (IsUnlimited) return ServiceResult.Success();

        var currentStock = StockQuantity.Create(StockQuantity);
        StockQuantity = currentStock.Add(quantity);

        UpdatedAt = now;
        IncrementVersion();

        var entry = StockLedgerEntry.StockIn(
            VariantId, quantity, StockQuantity, 0, now, null, reason, userId: userId);

        _ledgerEntries.Add(entry);
        RaiseDomainEvent(new StockRestoredEvent(Id, VariantId, StockQuantity, quantity, reason));

        return ServiceResult.Success();
    }

    public ServiceResult AdjustStock(int quantityChange, UserId userId, string reason, DateTime now)
    {
        if (IsUnlimited) return ServiceResult.Failure(new Error("Inventory.NotApplicable", "واریانت نامحدود قابل تنظیم دستی نیست."));

        var currentStock = StockQuantity.Create(StockQuantity);

        if (quantityChange < 0)
        {
            var subtractResult = currentStock.TrySubtract(Math.Abs(quantityChange));
            if (subtractResult.IsFailure) return ServiceResult.Failure(subtractResult.Error);
            StockQuantity = subtractResult.Value;
        }
        else
        {
            StockQuantity = currentStock.Add(quantityChange);
        }

        UpdatedAt = now;
        IncrementVersion();

        var entry = StockLedgerEntry.Adjustment(VariantId, quantityChange, StockQuantity, reason, now, userId);
        _ledgerEntries.Add(entry);

        RaiseDomainEvent(new StockAdjustedEvent(Id, VariantId, StockQuantity, quantityChange, reason));

        return ServiceResult.Success();
    }

    public ServiceResult AdjustStockTo(
    int targetQuantity,
    string reason,
    DateTime now,
    UserId? userId = null,
    string? referenceNumber = null)
    {
        if (targetQuantity < 0)
            return ServiceResult.Failure(new Error(
                "Inventory.InvalidQuantity",
                "موجودی هدف نمی‌تواند منفی باشد."));

        if (IsUnlimited)
            return ServiceResult.Success();

        var diff = targetQuantity - StockQuantity.Value;

        if (diff == 0)
            return ServiceResult.Success();

        return diff > 0
            ? IncreaseStock(diff, reason, now, userId, referenceNumber)
            : DecreaseStock(-diff, reason, now, userId, referenceNumber);
    }

    public ServiceResult RecordDamage(
        int quantity,
        UserId userId,
        string reason,
        DateTime now)
    {
        if (quantity <= 0) return ServiceResult.Failure(new Error("Inventory.InvalidQuantity", "مقدار باید بزرگتر از صفر باشد."));
        if (IsUnlimited) return ServiceResult.Failure(new Error("Inventory.NotApplicable", "واریانت نامحدود قابل ثبت خسارت نیست."));

        var currentStock = StockQuantity.Create(StockQuantity);
        var subtractResult = currentStock.TrySubtract(quantity);
        if (subtractResult.IsFailure) return ServiceResult.Failure(subtractResult.Error);

        StockQuantity = subtractResult.Value;
        UpdatedAt = now;
        IncrementVersion();

        var entry = StockLedgerEntry.Adjustment(
            VariantId, -quantity, StockQuantity, $"ضایعات: {reason}", now, userId);

        _ledgerEntries.Add(entry);

        return ServiceResult.Success();
    }

    public ServiceResult Reconcile(StockQuantity calculatedStockFromLedger, UserId userId, DateTime now)
    {
        if (IsUnlimited) return ServiceResult.Success();

        var difference = calculatedStockFromLedger - StockQuantity;
        if (difference == 0) return ServiceResult.Success();

        StockQuantity = calculatedStockFromLedger;
        UpdatedAt = now;
        IncrementVersion();

        var entry = StockLedgerEntry.Adjustment(
            VariantId, difference, StockQuantity,
            $"انبارگردانی: اختلاف {difference} واحد", now, userId);

        _ledgerEntries.Add(entry);

        return ServiceResult.Success();
    }

    public bool CanFulfill(int quantity) =>
        IsUnlimited || AvailableQuantity >= quantity;
}

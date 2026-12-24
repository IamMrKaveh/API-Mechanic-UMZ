using Domain.Purchase.Enums;
using Domain.Purchase.ValueObjects;
using Domain.Inventory.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Domain.Purchase.Aggregates;

public sealed class PurchaseOrderLine : Entity<Guid>
{
    private PurchaseOrderLine()
    { }

    public PurchaseOrderId PurchaseOrderId { get; private set; } = default!;
    public VariantId VariantId { get; private set; } = default!;
    public int Quantity { get; private set; }

    internal static PurchaseOrderLine Create(PurchaseOrderId orderId, VariantId variantId, int quantity)
    {
        if (variantId is null)
            throw new DomainException("واریانت ردیف سفارش خرید الزامی است.");

        if (quantity <= 0)
            throw new DomainException("تعداد ردیف سفارش خرید باید بزرگ‌تر از صفر باشد.");

        return new PurchaseOrderLine
        {
            Id = Guid.NewGuid(),
            PurchaseOrderId = orderId,
            VariantId = variantId,
            Quantity = quantity
        };
    }
}

public sealed class PurchaseOrder : AggregateRoot<PurchaseOrderId>
{
    private readonly List<PurchaseOrderLine> _lines = [];

    private PurchaseOrder()
    { }

    public SupplierId SupplierId { get; private set; } = default!;
    public WarehouseId? WarehouseId { get; private set; }
    public PurchaseOrderStatus Status { get; private set; }
    public string? Note { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ReceivedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public IReadOnlyCollection<PurchaseOrderLine> Lines => _lines.AsReadOnly();

    public static PurchaseOrder Create(
        SupplierId supplierId,
        WarehouseId? warehouseId,
        IEnumerable<(VariantId VariantId, int Quantity)> lines,
        string? note,
        DateTime now)
    {
        if (supplierId is null)
            throw new DomainException("تأمین‌کننده سفارش خرید الزامی است.");

        var resolved = lines?.ToList() ?? [];
        if (resolved.Count == 0)
            throw new DomainException("سفارش خرید باید حداقل یک ردیف داشته باشد.");

        var order = new PurchaseOrder
        {
            Id = PurchaseOrderId.NewId(),
            SupplierId = supplierId,
            WarehouseId = warehouseId,
            Status = PurchaseOrderStatus.Pending,
            Note = note?.Trim(),
            CreatedAt = now
        };

        foreach (var line in resolved)
            order._lines.Add(PurchaseOrderLine.Create(order.Id, line.VariantId, line.Quantity));

        return order;
    }

    public void UpdateLines(IEnumerable<(VariantId VariantId, int Quantity)> lines, DateTime now)
    {
        EnsurePending("ویرایش");

        var resolved = lines?.ToList() ?? [];
        if (resolved.Count == 0)
            throw new DomainException("سفارش خرید باید حداقل یک ردیف داشته باشد.");

        _lines.Clear();
        foreach (var line in resolved)
            _lines.Add(PurchaseOrderLine.Create(Id, line.VariantId, line.Quantity));

        IncrementVersion();
    }

    public void Receive(WarehouseId? warehouseId, DateTime now)
    {
        EnsurePending("دریافت");

        if (warehouseId is not null)
            WarehouseId = warehouseId;

        Status = PurchaseOrderStatus.Received;
        ReceivedAt = now;
        IncrementVersion();
    }

    public void Cancel(DateTime now)
    {
        EnsurePending("لغو");

        Status = PurchaseOrderStatus.Cancelled;
        CancelledAt = now;
        IncrementVersion();
    }

    private void EnsurePending(string action)
    {
        if (Status != PurchaseOrderStatus.Pending)
            throw new DomainException($"سفارش خرید در وضعیت فعلی قابل {action} نیست.");
    }
}

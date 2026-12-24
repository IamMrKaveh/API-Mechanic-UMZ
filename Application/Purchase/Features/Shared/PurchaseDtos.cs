namespace Application.Purchase.Features.Shared;

public sealed record SupplierDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? ContactName { get; init; }
    public string? PhoneNumber { get; init; }
    public string? Email { get; init; }
    public int? LeadTimeDays { get; init; }
    public bool IsActive { get; init; }
}

public sealed record PurchaseSuggestionDto
{
    public Guid VariantId { get; init; }
    public string Sku { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public Guid? SupplierId { get; init; }
    public string? SupplierName { get; init; }
    public int? LeadTimeDays { get; init; }
    public int OnHand { get; init; }
    public int Reserved { get; init; }
    public int Incoming { get; init; }
    public int SoldInWindow { get; init; }
    public int SalesWindowDays { get; init; }
    public decimal AverageDailySales { get; init; }
    public int SafetyDays { get; init; }
    public int? ReorderPoint { get; init; }
    public int SuggestedQuantity { get; init; }
    public bool LeadTimeMissing { get; init; }
    public string Explanation { get; init; } = string.Empty;
}

public sealed record PurchaseOrderLineDto
{
    public Guid Id { get; init; }
    public Guid VariantId { get; init; }
    public int Quantity { get; init; }
}

public sealed record PurchaseOrderDto
{
    public Guid Id { get; init; }
    public Guid SupplierId { get; init; }
    public string SupplierName { get; init; } = string.Empty;
    public Guid? WarehouseId { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? Note { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ReceivedAt { get; init; }
    public DateTime? CancelledAt { get; init; }
    public IReadOnlyList<PurchaseOrderLineDto> Lines { get; init; } = [];
}

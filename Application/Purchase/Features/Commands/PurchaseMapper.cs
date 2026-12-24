using Application.Purchase.Features.Shared;
using Domain.Purchase.Aggregates;
using Domain.Purchase.Services;

namespace Application.Purchase.Features.Commands;

public static class PurchaseMapper
{
    public static SupplierDto ToDto(Supplier supplier) => new()
    {
        Id = supplier.Id.Value,
        Name = supplier.Name,
        ContactName = supplier.ContactName,
        PhoneNumber = supplier.PhoneNumber,
        Email = supplier.Email,
        LeadTimeDays = supplier.LeadTimeDays,
        IsActive = supplier.IsActive
    };

    public static PurchaseSuggestionDto ToDto(PurchaseSuggestion suggestion) => new()
    {
        VariantId = suggestion.VariantId,
        Sku = suggestion.Sku,
        ProductName = suggestion.ProductName,
        SupplierId = suggestion.SupplierId,
        SupplierName = suggestion.SupplierName,
        LeadTimeDays = suggestion.LeadTimeDays,
        OnHand = suggestion.OnHand,
        Reserved = suggestion.Reserved,
        Incoming = suggestion.Incoming,
        SoldInWindow = suggestion.SoldInWindow,
        SalesWindowDays = suggestion.SalesWindowDays,
        AverageDailySales = suggestion.AverageDailySales,
        SafetyDays = suggestion.SafetyDays,
        ReorderPoint = suggestion.ReorderPoint,
        SuggestedQuantity = suggestion.SuggestedQuantity,
        LeadTimeMissing = suggestion.LeadTimeMissing,
        Explanation = suggestion.Explanation
    };

    public static PurchaseOrderDto ToDto(PurchaseOrder order, string supplierName) => new()
    {
        Id = order.Id.Value,
        SupplierId = order.SupplierId.Value,
        SupplierName = supplierName,
        WarehouseId = order.WarehouseId?.Value,
        Status = order.Status.ToString(),
        Note = order.Note,
        CreatedAt = order.CreatedAt,
        ReceivedAt = order.ReceivedAt,
        CancelledAt = order.CancelledAt,
        Lines = order.Lines
            .Select(l => new PurchaseOrderLineDto
            {
                Id = l.Id,
                VariantId = l.VariantId.Value,
                Quantity = l.Quantity
            })
            .ToList()
    };
}

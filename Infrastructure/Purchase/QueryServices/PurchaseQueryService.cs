using Application.Purchase.Contracts;
using Application.Purchase.Features.Commands;
using Application.Purchase.Features.Shared;
using Application.Purchase.Options;
using Domain.Purchase.Aggregates;
using Domain.Purchase.Enums;
using Domain.Purchase.Services;
using Microsoft.Extensions.Options;
using SharedKernel.Abstractions.Interfaces;

namespace Infrastructure.Purchase.QueryServices;

public sealed class PurchaseQueryService(
    DBContext context,
    IDateTimeProvider dateTimeProvider,
    IOptions<PurchasePlanningOptions> options) : IPurchaseQueryService
{
    private readonly PurchasePlanningOptions _options = options.Value;

    public async Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(CancellationToken ct = default)
    {
        var suppliers = await context.Suppliers
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .ToListAsync(ct);

        return suppliers.Select(PurchaseMapper.ToDto).ToList();
    }

    public async Task<IReadOnlyList<PurchaseSuggestionDto>> GetSuggestionsAsync(CancellationToken ct = default)
    {
        var windowStart = dateTimeProvider.UtcNow.AddDays(-_options.SalesWindowDays);

        var variants = await context.ProductVariants
            .AsNoTracking()
            .Include(v => v.Product)
            .OrderBy(v => v.Sku)
            .Take(_options.SuggestionLimit)
            .Select(v => new { v.Id, v.Sku, v.Product.Name })
            .ToListAsync(ct);

        if (variants.Count == 0)
            return [];

        var variantIds = variants.Select(v => v.Id.Value).ToList();

        var inventories = await context.Inventories
            .AsNoTracking()
            .Where(i => variantIds.Contains(i.VariantId.Value))
            .Select(i => new { i.VariantId, i.StockQuantity, i.ReservedQuantity, i.IsUnlimited })
            .ToListAsync(ct);

        var soldRows = await context.OrderItems
            .AsNoTracking()
            .Where(oi => variantIds.Contains(oi.VariantId.Value)
                && oi.Order.CreatedAt >= windowStart
                && (oi.Order.Status == Domain.Order.ValueObjects.OrderStatusValue.Paid
                    || oi.Order.Status == Domain.Order.ValueObjects.OrderStatusValue.Processing
                    || oi.Order.Status == Domain.Order.ValueObjects.OrderStatusValue.Shipped
                    || oi.Order.Status == Domain.Order.ValueObjects.OrderStatusValue.Delivered))
            .GroupBy(oi => oi.VariantId)
            .Select(g => new { VariantId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToListAsync(ct);

        var pendingLines = await context.PurchaseOrders
            .AsNoTracking()
            .Where(o => o.Status == PurchaseOrderStatus.Pending)
            .SelectMany(o => o.Lines)
            .Where(l => variantIds.Contains(l.VariantId.Value))
            .GroupBy(l => l.VariantId)
            .Select(g => new { VariantId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToListAsync(ct);

        var links = await context.SupplierVariants
            .AsNoTracking()
            .Where(l => variantIds.Contains(l.VariantId.Value))
            .ToListAsync(ct);

        var supplierIds = links.Select(l => l.SupplierId.Value).Distinct().ToList();
        var suppliers = await context.Suppliers
            .AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id.Value))
            .ToListAsync(ct);

        var suggestions = new List<PurchaseSuggestionDto>(variants.Count);

        foreach (var variant in variants)
        {
            var inventory = inventories.FirstOrDefault(i => i.VariantId.Value == variant.Id.Value);
            var onHand = inventory is null || inventory.IsUnlimited ? 0 : inventory.StockQuantity.Value;
            var reserved = inventory is null || inventory.IsUnlimited ? 0 : inventory.ReservedQuantity.Value;
            var sold = soldRows.FirstOrDefault(r => r.VariantId == variant.Id)?.Quantity ?? 0;
            var incoming = pendingLines.FirstOrDefault(r => r.VariantId == variant.Id)?.Quantity ?? 0;

            var primaryLink = links
                .Where(l => l.VariantId == variant.Id && l.IsPrimary)
                .Select(l => l.SupplierId)
                .FirstOrDefault();

            var supplier = primaryLink is null
                ? null
                : suppliers.FirstOrDefault(s => s.Id == primaryLink);

            var suggestion = PurchasePlanner.Suggest(
                new PurchaseSuggestionInput(
                    variant.Id.Value,
                    variant.Sku.Value,
                    variant.Name.Value,
                    supplier?.Id.Value,
                    supplier?.Name,
                    supplier?.LeadTimeDays,
                    onHand,
                    reserved,
                    incoming,
                    sold),
                _options.SalesWindowDays,
                _options.SafetyDays);

            suggestions.Add(PurchaseMapper.ToDto(suggestion));
        }

        return suggestions
            .OrderByDescending(s => s.SuggestedQuantity)
            .ThenBy(s => s.Sku)
            .ToList();
    }

    public async Task<IReadOnlyList<PurchaseOrderDto>> GetOrdersAsync(CancellationToken ct = default)
    {
        var orders = await context.PurchaseOrders
            .AsNoTracking()
            .Include(o => o.Lines)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(ct);

        var supplierNames = await GetSupplierNamesAsync(ct);

        return orders
            .Select(o => PurchaseMapper.ToDto(o, supplierNames.GetValueOrDefault(o.SupplierId.Value, string.Empty)))
            .ToList();
    }

    public async Task<PurchaseOrderDto?> GetOrderByIdAsync(Guid id, CancellationToken ct = default)
    {
        var order = await context.PurchaseOrders
            .AsNoTracking()
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        if (order is null)
            return null;

        var supplier = await context.Suppliers
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == order.SupplierId, ct);

        return PurchaseMapper.ToDto(order, supplier?.Name ?? string.Empty);
    }

    private async Task<Dictionary<Guid, string>> GetSupplierNamesAsync(CancellationToken ct)
        => await context.Suppliers
            .AsNoTracking()
            .ToDictionaryAsync(s => s.Id.Value, s => s.Name, ct);
}

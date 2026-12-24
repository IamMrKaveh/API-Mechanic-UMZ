using Application.Pricing.Contracts;
using Application.Pricing.Features.Commands;
using Application.Pricing.Features.Shared;
using Application.Pricing.Options;
using Domain.Inventory.Enums;
using Microsoft.Extensions.Options;
using SharedKernel.Abstractions.Interfaces;

namespace Infrastructure.Pricing.QueryServices;

public sealed class PricingQueryService(DBContext context) : IPricingQueryService
{
    public async Task<IReadOnlyList<PriceSuggestionDto>> GetSuggestionsAsync(CancellationToken ct = default)
    {
        var suggestions = await context.PriceSuggestions
            .AsNoTracking()
            .OrderByDescending(s => s.CreatedAt)
            .Take(200)
            .ToListAsync(ct);

        if (suggestions.Count == 0)
            return [];

        var variantIds = suggestions.Select(s => s.VariantId.Value).Distinct().ToList();
        var variants = await context.ProductVariants
            .AsNoTracking()
            .Include(v => v.Product)
            .Where(v => variantIds.Contains(v.Id.Value))
            .Select(v => new { v.Id, v.Sku, ProductName = v.Product.Name })
            .ToListAsync(ct);

        return suggestions
            .Select(s =>
            {
                var variant = variants.FirstOrDefault(v => v.Id == s.VariantId);
                return PricingMapper.ToDto(
                    s,
                    variant?.Sku.Value ?? string.Empty,
                    variant?.ProductName.Value ?? string.Empty);
            })
            .ToList();
    }
}

public sealed class PriceSignalReader(
    DBContext context,
    IDateTimeProvider dateTimeProvider,
    IOptions<DynamicPricingOptions> options) : IPriceSignalReader
{
    private readonly DynamicPricingOptions _options = options.Value;

    public async Task<IReadOnlyList<PriceSignalDto>> ReadSignalsAsync(int limit, CancellationToken ct = default)
    {
        var windowStart = dateTimeProvider.UtcNow.AddDays(-_options.SalesWindowDays);
        var take = limit <= 0 ? 200 : limit;

        var variants = await context.ProductVariants
            .AsNoTracking()
            .Include(v => v.Product)
            .OrderBy(v => v.Sku)
            .Take(take)
            .Select(v => new
            {
                v.Id,
                v.Sku,
                ProductName = v.Product.Name,
                SellingPrice = v.SellingPrice.Amount
            })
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

        var costRows = await context.StockLedgerEntries
            .AsNoTracking()
            .Where(e => variantIds.Contains(e.VariantId.Value) && e.EventType == StockEventType.StockIn)
            .GroupBy(e => e.VariantId)
            .Select(g => new
            {
                VariantId = g.Key,
                UnitCost = g.OrderByDescending(x => x.CreatedAt).Select(x => x.UnitCost).FirstOrDefault()
            })
            .ToListAsync(ct);

        var acceptedRows = await context.PriceSuggestions
            .AsNoTracking()
            .Where(s => variantIds.Contains(s.VariantId.Value)
                && s.Status == Domain.Pricing.Enums.PriceSuggestionStatus.Accepted)
            .GroupBy(s => s.VariantId)
            .Select(g => new { VariantId = g.Key, LastDecidedAt = g.Max(x => x.DecidedAt) })
            .ToListAsync(ct);

        var windowDays = _options.SalesWindowDays <= 0 ? 1 : _options.SalesWindowDays;

        return variants
            .Select(v =>
            {
                var inventory = inventories.FirstOrDefault(i => i.VariantId.Value == v.Id.Value);
                var available = inventory is null || inventory.IsUnlimited
                    ? 0
                    : inventory.StockQuantity.Value - inventory.ReservedQuantity.Value;
                var sold = soldRows.FirstOrDefault(r => r.VariantId == v.Id)?.Quantity ?? 0;
                var cost = costRows.FirstOrDefault(r => r.VariantId == v.Id)?.UnitCost;

                return new PriceSignalDto
                {
                    VariantId = v.Id.Value,
                    Sku = v.Sku.Value,
                    ProductName = v.ProductName.Value,
                    CurrentPrice = v.SellingPrice,
                    AverageDailySales = Math.Round(sold / (decimal)windowDays, 4, MidpointRounding.AwayFromZero),
                    AvailableStock = Math.Max(available, 0),
                    UnitCost = cost is > 0 ? cost : null,
                    LastAcceptedChangeAt = acceptedRows.FirstOrDefault(r => r.VariantId == v.Id)?.LastDecidedAt
                };
            })
            .ToList();
    }
}

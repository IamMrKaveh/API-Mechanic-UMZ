using Application.Inventory.Features.Shared;
using Domain.Inventory.Enums;
using Domain.Product.ValueObjects;
using Domain.Variant.ValueObjects;
using Mapster;

namespace Infrastructure.Inventory.QueryServices;

public sealed class InventoryQueryService(DBContext context) : IInventoryQueryService
{
    public async Task<InventoryDto?> GetByVariantIdAsync(
        VariantId variantId,
        CancellationToken ct = default)
    {
        var inventory = await context.Inventories
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.VariantId == variantId, ct);
        return inventory?.Adapt<InventoryDto>();
    }

    public async Task<IReadOnlyList<VariantAvailabilityDto>> GetBatchAvailabilityAsync(
        ICollection<VariantId> variantIds,
        CancellationToken ct = default)
    {
        if (variantIds is null || variantIds.Count == 0)
            return Array.Empty<VariantAvailabilityDto>();

        var idList = variantIds.ToList();

        var inventories = await context.Inventories
            .AsNoTracking()
            .Where(i => idList.Contains(i.VariantId))
            .ToListAsync(ct);

        return inventories.Select(i => new VariantAvailabilityDto
        {
            VariantId = i.VariantId.Value,
            IsAvailable = i.IsInStock,
            AvailableQuantity = i.AvailableQuantity,
            IsUnlimited = i.IsUnlimited,
            IsLowStock = i.IsLowStock
        }).ToList().AsReadOnly();
    }

    public async Task<PaginatedResult<InventoryTransactionDto>> GetTransactionsPagedAsync(
        VariantId? variantId,
        string? transactionType,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = context.StockLedgerEntries.AsNoTracking().AsQueryable();

        if (variantId is not null)
            query = query.Where(e => e.VariantId == variantId);
        if (!string.IsNullOrWhiteSpace(transactionType) &&
            Enum.TryParse<StockEventType>(transactionType, ignoreCase: true, out var eventType))
            query = query.Where(e => e.EventType == eventType);
        if (fromDate.HasValue)
            query = query.Where(e => e.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(e => e.CreatedAt <= toDate.Value);

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new
            {
                e.Id,
                e.VariantId,
                e.EventType,
                e.QuantityDelta,
                e.BalanceAfter,
                e.ReferenceNumber,
                e.Note,
                e.CreatedAt
            })
            .ToListAsync(ct);

        var items = rows.Select(e => new InventoryTransactionDto
        {
            Id = e.Id.Value,
            VariantId = e.VariantId.Value,
            TransactionType = e.EventType.ToString(),
            QuantityChange = e.QuantityDelta,
            BalanceAfter = e.BalanceAfter,
            ReferenceNumber = e.ReferenceNumber,
            Notes = e.Note,
            CreatedAt = e.CreatedAt
        }).ToList();

        return PaginatedResult<InventoryTransactionDto>.Create(items, total, page, pageSize);
    }

    public async Task<IEnumerable<LowStockItemDto>> GetLowStockProductsAsync(
        int threshold, CancellationToken ct = default)
    {
        var result = await context.Inventories
            .AsNoTracking()
            .Select(i => new
            {
                ProductId = i.Variant.ProductId,
                VariantId = i.VariantId,
                ProductName = i.Variant.Product.Name.Value,
                Sku = i.Variant.Sku.Value,
                Stock = i.StockQuantity.Value,
                Reserved = i.ReservedQuantity.Value,
                i.IsUnlimited,
                i.LowStockThreshold
            })
            .Where(x => !x.IsUnlimited
                        && (x.Stock - x.Reserved) > 0
                        && (x.Stock - x.Reserved) <= threshold)
            .OrderBy(x => x.Stock)
            .Select(x => new LowStockItemDto
            {
                ProductId = x.ProductId.Value,
                VariantId = x.VariantId.Value,
                ProductName = x.ProductName,
                Sku = x.Sku,
                StockQuantity = x.Stock,
                LowStockThreshold = x.LowStockThreshold
            })
            .ToListAsync(ct);
        return result;
    }

    public async Task<IEnumerable<OutOfStockItemDto>> GetOutOfStockProductsAsync(CancellationToken ct = default)
    {
        var result = await context.Inventories
            .AsNoTracking()
            .Select(i => new
            {
                VariantId = i.VariantId,
                ProductName = i.Variant.Product.Name.Value,
                Sku = i.Variant.Sku.Value,
                Stock = i.StockQuantity.Value,
                Reserved = i.ReservedQuantity.Value,
                i.IsUnlimited
            })
            .Where(x => !x.IsUnlimited && (x.Stock - x.Reserved) <= 0)
            .Select(x => new OutOfStockItemDto
            {
                VariantId = x.VariantId.Value,
                ProductName = x.ProductName,
                Sku = x.Sku
            })
            .ToListAsync(ct);
        return result;
    }

    public async Task<InventoryStatisticsDto?> GetStatisticsAsync(CancellationToken ct = default)
    {
        var flat = await context.Inventories
            .AsNoTracking()
            .Select(i => new
            {
                Stock = i.StockQuantity.Value,
                Reserved = i.ReservedQuantity.Value,
                i.IsUnlimited,
                i.LowStockThreshold
            })
            .ToListAsync(ct);

        if (flat.Count == 0)
            return null;

        var total = flat.Count;
        var unlimited = flat.Count(x => x.IsUnlimited);
        var inStock = flat.Count(x => x.IsUnlimited || (x.Stock - x.Reserved) > 0);
        var outOfStock = flat.Count(x => !x.IsUnlimited && (x.Stock - x.Reserved) <= 0);
        var lowStock = flat.Count(x => !x.IsUnlimited
                                        && (x.Stock - x.Reserved) > 0
                                        && (x.Stock - x.Reserved) <= x.LowStockThreshold);

        return new InventoryStatisticsDto
        {
            TotalVariants = total,
            UnlimitedVariants = unlimited,
            InStockVariants = inStock,
            OutOfStockVariants = outOfStock,
            LowStockVariants = lowStock
        };
    }

    public async Task<InventoryStatusDto?> GetInventoryStatusAsync(
        VariantId variantId,
        CancellationToken ct = default)
    {
        var inventory = await context.Inventories
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.VariantId == variantId, ct);

        if (inventory is null) return null;

        return new InventoryStatusDto
        {
            VariantId = inventory.VariantId.Value,
            StockQuantity = inventory.StockQuantity.Value,
            ReservedQuantity = inventory.ReservedQuantity.Value,
            AvailableStock = inventory.AvailableQuantity,
            IsInStock = inventory.IsInStock,
            IsUnlimited = inventory.IsUnlimited,
            IsLowStock = inventory.IsLowStock
        };
    }

    public async Task<IReadOnlyList<InventoryStatusDto>> GetInventoryStatusesByProductAsync(
        ProductId productId,
        CancellationToken ct = default)
    {
        var variantIds = await context.ProductVariants
            .AsNoTracking()
            .Where(v => v.ProductId == productId && !v.IsDeleted)
            .Select(v => v.Id)
            .ToListAsync(ct);

        if (variantIds.Count == 0)
            return Array.Empty<InventoryStatusDto>();

        var inventories = await context.Inventories
            .AsNoTracking()
            .Where(i => variantIds.Contains(i.VariantId))
            .ToListAsync(ct);

        var inventoryByVariant = inventories.ToDictionary(i => i.VariantId);

        return variantIds
            .Select(vid =>
            {
                inventoryByVariant.TryGetValue(vid, out var inv);
                return new InventoryStatusDto
                {
                    VariantId = vid.Value,
                    StockQuantity = inv?.StockQuantity.Value ?? 0,
                    ReservedQuantity = inv?.ReservedQuantity.Value ?? 0,
                    AvailableStock = inv?.AvailableQuantity ?? 0,
                    IsInStock = inv?.IsInStock ?? false,
                    IsUnlimited = inv?.IsUnlimited ?? false,
                    IsLowStock = inv?.IsLowStock ?? false
                };
            })
            .ToList();
    }

    public async Task<IEnumerable<WarehouseStockDto>> GetWarehouseStockByVariantAsync(
        VariantId variantId,
        CancellationToken ct = default)
    {
        var inventory = await context.Inventories
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.VariantId == variantId, ct);

        if (inventory is null)
            return [];

        var ledgerByWarehouse = await context.StockLedgerEntries
            .AsNoTracking()
            .Where(e => e.VariantId == variantId && e.WarehouseId != null)
            .GroupBy(e => e.WarehouseId)
            .Select(g => new
            {
                WarehouseId = g.Key,
                NetQuantity = g.Sum(e => e.QuantityDelta)
            })
            .Where(x => x.NetQuantity > 0)
            .ToListAsync(ct);

        if (ledgerByWarehouse.Count == 0)
        {
            var defaultWarehouse = await context.Warehouses
                .AsNoTracking()
                .Where(w => w.IsDefault && w.IsActive)
                .FirstOrDefaultAsync(ct);

            return
            [
                new WarehouseStockDto
                {
                    WarehouseId = defaultWarehouse?.Id.Value ?? Guid.Empty,
                    WarehouseName = defaultWarehouse?.Name,
                    VariantId = inventory.VariantId.Value,
                    Quantity = inventory.StockQuantity.Value,
                    ReservedQuantity = inventory.ReservedQuantity.Value
                }
            ];
        }

        var warehouseIds = ledgerByWarehouse
            .Select(x => x.WarehouseId!)
            .ToList();

        var warehouses = await context.Warehouses
            .AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id.Value, w => w.Name, ct);

        var totalNet = ledgerByWarehouse.Sum(x => x.NetQuantity);

        return ledgerByWarehouse.Select(x => new WarehouseStockDto
        {
            WarehouseId = x.WarehouseId!.Value,
            WarehouseName = warehouses.GetValueOrDefault(x.WarehouseId!.Value),
            VariantId = inventory.VariantId.Value,
            Quantity = Math.Max(0, x.NetQuantity),
            ReservedQuantity = totalNet > 0
                ? (int)Math.Round((double)x.NetQuantity / totalNet * inventory.ReservedQuantity.Value)
                : 0
        });
    }
}

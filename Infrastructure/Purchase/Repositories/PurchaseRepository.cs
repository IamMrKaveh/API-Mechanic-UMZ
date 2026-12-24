using Domain.Purchase.Aggregates;
using Domain.Purchase.Entities;
using Domain.Purchase.Interfaces;
using Domain.Purchase.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Infrastructure.Purchase.Repositories;

public sealed class PurchaseRepository(DBContext context) : IPurchaseRepository
{
    public async Task<IReadOnlyList<Supplier>> ListSuppliersAsync(CancellationToken ct = default)
        => await context.Suppliers
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .ToListAsync(ct);

    public Task<Supplier?> GetSupplierByIdAsync(SupplierId id, CancellationToken ct = default)
        => context.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task AddSupplierAsync(Supplier supplier, CancellationToken ct = default)
        => await context.Suppliers.AddAsync(supplier, ct);

    public void UpdateSupplier(Supplier supplier)
        => context.Suppliers.Update(supplier);

    public Task<PurchaseOrder?> GetOrderByIdAsync(PurchaseOrderId id, CancellationToken ct = default)
        => context.PurchaseOrders
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<IReadOnlyList<PurchaseOrder>> ListOrdersAsync(CancellationToken ct = default)
        => await context.PurchaseOrders
            .AsNoTracking()
            .Include(o => o.Lines)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(ct);

    public async Task AddOrderAsync(PurchaseOrder order, CancellationToken ct = default)
        => await context.PurchaseOrders.AddAsync(order, ct);

    public void UpdateOrder(PurchaseOrder order)
        => context.PurchaseOrders.Update(order);

    public async Task<int> SumPendingQuantityAsync(Guid variantId, CancellationToken ct = default)
        => await context.PurchaseOrders
            .AsNoTracking()
            .Where(o => o.Status == Domain.Purchase.Enums.PurchaseOrderStatus.Pending)
            .SelectMany(o => o.Lines)
            .Where(l => l.VariantId.Value == variantId)
            .SumAsync(l => l.Quantity, ct);

    public async Task<IReadOnlyList<SupplierVariant>> ListVariantSuppliersAsync(
        Guid variantId,
        CancellationToken ct = default)
        => await context.SupplierVariants
            .Where(l => l.VariantId.Value == variantId)
            .ToListAsync(ct);

    public async Task AddVariantSupplierAsync(SupplierVariant link, CancellationToken ct = default)
        => await context.SupplierVariants.AddAsync(link, ct);

    public void UpdateVariantSupplier(SupplierVariant link)
        => context.SupplierVariants.Update(link);
}

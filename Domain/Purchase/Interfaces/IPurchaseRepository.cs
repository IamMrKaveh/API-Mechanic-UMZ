using Domain.Purchase.Aggregates;
using Domain.Purchase.Entities;
using Domain.Purchase.ValueObjects;

namespace Domain.Purchase.Interfaces;

public interface IPurchaseRepository
{
    Task<IReadOnlyList<Supplier>> ListSuppliersAsync(CancellationToken ct = default);

    Task<Supplier?> GetSupplierByIdAsync(SupplierId id, CancellationToken ct = default);

    Task AddSupplierAsync(Supplier supplier, CancellationToken ct = default);

    void UpdateSupplier(Supplier supplier);

    Task<PurchaseOrder?> GetOrderByIdAsync(PurchaseOrderId id, CancellationToken ct = default);

    Task<IReadOnlyList<PurchaseOrder>> ListOrdersAsync(CancellationToken ct = default);

    Task AddOrderAsync(PurchaseOrder order, CancellationToken ct = default);

    void UpdateOrder(PurchaseOrder order);

    Task<int> SumPendingQuantityAsync(Guid variantId, CancellationToken ct = default);

    Task<IReadOnlyList<SupplierVariant>> ListVariantSuppliersAsync(Guid variantId, CancellationToken ct = default);

    Task AddVariantSupplierAsync(SupplierVariant link, CancellationToken ct = default);

    void UpdateVariantSupplier(SupplierVariant link);
}

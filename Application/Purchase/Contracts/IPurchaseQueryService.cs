using Application.Purchase.Features.Shared;

namespace Application.Purchase.Contracts;

public interface IPurchaseQueryService
{
    Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(CancellationToken ct = default);

    Task<IReadOnlyList<PurchaseSuggestionDto>> GetSuggestionsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<PurchaseOrderDto>> GetOrdersAsync(CancellationToken ct = default);

    Task<PurchaseOrderDto?> GetOrderByIdAsync(Guid id, CancellationToken ct = default);
}

using Application.Tax.Features.Shared;

namespace Application.Tax.Contracts;

public interface ITaxQueryService
{
    Task<IReadOnlyList<TaxCategoryDto>> GetCategoriesAsync(CancellationToken ct = default);

    Task<IReadOnlyList<TaxRateDto>> GetRatesAsync(Guid? categoryId, CancellationToken ct = default);

    Task<IReadOnlyList<SellerIdentityDto>> GetSellerIdentitiesAsync(CancellationToken ct = default);

    Task<PaginatedResult<InvoiceListItemDto>> GetInvoicesAsync(
        string? type,
        string? status,
        Guid? orderId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<IReadOnlyList<InvoiceDto>> GetOrderInvoicesAsync(Guid orderId, CancellationToken ct = default);

    Task<bool> IsOrderOwnedByAsync(Guid orderId, Guid? userId, CancellationToken ct = default);

    Task<string?> ExportInvoiceAsync(Guid invoiceId, CancellationToken ct = default);
}

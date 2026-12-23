using Domain.Tax.Aggregates;
using Domain.Tax.Entities;
using Domain.Tax.ValueObjects;

namespace Domain.Tax.Interfaces;

public interface ITaxRepository
{
    Task<IReadOnlyList<TaxCategory>> ListCategoriesAsync(CancellationToken ct = default);

    Task<TaxCategory?> GetCategoryByIdAsync(TaxCategoryId id, CancellationToken ct = default);

    Task<TaxCategory?> GetDefaultCategoryAsync(CancellationToken ct = default);

    Task<IReadOnlyList<TaxRate>> ListRatesAsync(TaxCategoryId? categoryId, CancellationToken ct = default);

    Task<TaxRate?> GetEffectiveRateAsync(TaxCategoryId categoryId, DateTime moment, CancellationToken ct = default);

    Task AddCategoryAsync(TaxCategory category, CancellationToken ct = default);

    Task AddRateAsync(TaxRate rate, CancellationToken ct = default);

    void UpdateCategory(TaxCategory category);

    Task<SellerIdentity?> GetSellerIdentityAsync(string sellerKey, CancellationToken ct = default);

    Task AddSellerIdentityAsync(SellerIdentity identity, CancellationToken ct = default);

    void UpdateSellerIdentity(SellerIdentity identity);
}

public interface IInvoiceRepository
{
    Task<Invoice?> GetByIdWithLinesAsync(InvoiceId id, CancellationToken ct = default);

    Task<Invoice?> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default);

    Task<IReadOnlyList<Invoice>> ListCreditNotesAsync(InvoiceId originalInvoiceId, CancellationToken ct = default);

    Task AddAsync(Invoice invoice, CancellationToken ct = default);

    void Update(Invoice invoice);

    Task<long> AllocateNextNumberAsync(string sellerKey, int fiscalYear, CancellationToken ct = default);
}

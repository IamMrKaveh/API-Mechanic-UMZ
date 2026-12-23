using Domain.Product.ValueObjects;

namespace Application.Tax.Contracts;

public interface IProductTaxCategoryReader
{
    Task<Domain.Tax.ValueObjects.TaxCategoryId?> GetTaxCategoryIdAsync(
        ProductId productId,
        CancellationToken ct = default);
}

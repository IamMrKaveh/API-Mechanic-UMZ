using Application.Tax.Contracts;
using Domain.Product.ValueObjects;

namespace Infrastructure.Tax.Services;

public sealed class ProductTaxCategoryReader(DBContext context) : IProductTaxCategoryReader
{
    public async Task<Domain.Tax.ValueObjects.TaxCategoryId?> GetTaxCategoryIdAsync(
        ProductId productId,
        CancellationToken ct = default)
        => await context.Products
            .AsNoTracking()
            .Where(p => p.Id == productId)
            .Select(p => p.TaxCategoryId)
            .FirstOrDefaultAsync(ct);
}

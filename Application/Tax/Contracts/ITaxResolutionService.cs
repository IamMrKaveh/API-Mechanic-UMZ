using Domain.Tax.Aggregates;
using Domain.Tax.Interfaces;
using Domain.Tax.Services;
using Domain.Tax.ValueObjects;

namespace Application.Tax.Contracts;

public sealed record ResolvedLineTax(
    string? TaxCategoryName,
    decimal Percentage,
    decimal TaxAmount);

public interface ITaxResolutionService
{
    Task<ResolvedLineTax> ResolveAsync(
        Domain.Product.ValueObjects.ProductId productId,
        decimal taxInclusiveAmount,
        DateTime moment,
        CancellationToken ct = default);

    Task<decimal> ResolveShippingTaxAsync(
        decimal shippingAmount,
        DateTime moment,
        CancellationToken ct = default);
}

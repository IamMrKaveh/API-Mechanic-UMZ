using Application.Tax.Contracts;
using Application.Tax.Options;
using Domain.Product.ValueObjects;
using Domain.Tax.Interfaces;
using Domain.Tax.Services;
using Microsoft.Extensions.Options;

namespace Application.Tax.Services;

public sealed class TaxResolutionService(
    ITaxRepository taxRepository,
    IProductTaxCategoryReader productTaxCategoryReader,
    IOptions<TaxOptions> options) : ITaxResolutionService
{
    private readonly TaxOptions _options = options.Value;

    public async Task<ResolvedLineTax> ResolveAsync(
        ProductId productId,
        decimal taxInclusiveAmount,
        DateTime moment,
        CancellationToken ct = default)
    {
        if (taxInclusiveAmount <= 0)
            return new ResolvedLineTax(null, 0m, 0m);

        var categoryId = await productTaxCategoryReader.GetTaxCategoryIdAsync(productId, ct);

        var category = categoryId is null
            ? await taxRepository.GetDefaultCategoryAsync(ct)
            : await taxRepository.GetCategoryByIdAsync(categoryId, ct);

        if (category is null || !category.IsActive)
            return new ResolvedLineTax(null, 0m, 0m);

        var rate = await taxRepository.GetEffectiveRateAsync(category.Id, moment, ct);

        if (rate is null)
            return new ResolvedLineTax(category.Name, 0m, 0m);

        var taxAmount = TaxCalculator.ExtractTax(taxInclusiveAmount, rate.Percentage);

        return new ResolvedLineTax(category.Name, rate.Percentage, taxAmount);
    }

    public async Task<decimal> ResolveShippingTaxAsync(
        decimal shippingAmount,
        DateTime moment,
        CancellationToken ct = default)
    {
        if (!_options.ShippingIsTaxable || shippingAmount <= 0)
            return 0m;

        var category = await taxRepository.GetDefaultCategoryAsync(ct);
        if (category is null || !category.IsActive)
            return 0m;

        var rate = await taxRepository.GetEffectiveRateAsync(category.Id, moment, ct);

        return rate is null ? 0m : TaxCalculator.ExtractTax(shippingAmount, rate.Percentage);
    }
}

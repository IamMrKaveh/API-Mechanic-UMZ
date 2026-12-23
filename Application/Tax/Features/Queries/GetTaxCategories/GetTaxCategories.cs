using Application.Tax.Contracts;
using Application.Tax.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.Features.Queries.GetTaxCategories;

public sealed record GetTaxCategoriesQuery : IQuery<IReadOnlyList<TaxCategoryDto>>;

public sealed class GetTaxCategoriesHandler(
    ITaxQueryService taxQueryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetTaxCategoriesQuery, IReadOnlyList<TaxCategoryDto>>
{
    public async Task<ServiceResult<IReadOnlyList<TaxCategoryDto>>> Handle(
        GetTaxCategoriesQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<IReadOnlyList<TaxCategoryDto>>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        return ServiceResult<IReadOnlyList<TaxCategoryDto>>.Success(
            await taxQueryService.GetCategoriesAsync(ct));
    }
}

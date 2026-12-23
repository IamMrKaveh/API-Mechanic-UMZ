using Application.Tax.Contracts;
using Application.Tax.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.Features.Queries.GetTaxRates;

public sealed record GetTaxRatesQuery(Guid? TaxCategoryId) : IQuery<IReadOnlyList<TaxRateDto>>;

public sealed class GetTaxRatesHandler(
    ITaxQueryService taxQueryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetTaxRatesQuery, IReadOnlyList<TaxRateDto>>
{
    public async Task<ServiceResult<IReadOnlyList<TaxRateDto>>> Handle(
        GetTaxRatesQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<IReadOnlyList<TaxRateDto>>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        return ServiceResult<IReadOnlyList<TaxRateDto>>.Success(
            await taxQueryService.GetRatesAsync(request.TaxCategoryId, ct));
    }
}

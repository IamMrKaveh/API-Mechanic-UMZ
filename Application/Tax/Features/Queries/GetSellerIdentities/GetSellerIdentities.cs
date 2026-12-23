using Application.Tax.Contracts;
using Application.Tax.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.Features.Queries.GetSellerIdentities;

public sealed record GetSellerIdentitiesQuery : IQuery<IReadOnlyList<SellerIdentityDto>>;

public sealed class GetSellerIdentitiesHandler(
    ITaxQueryService taxQueryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetSellerIdentitiesQuery, IReadOnlyList<SellerIdentityDto>>
{
    public async Task<ServiceResult<IReadOnlyList<SellerIdentityDto>>> Handle(
        GetSellerIdentitiesQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<IReadOnlyList<SellerIdentityDto>>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        return ServiceResult<IReadOnlyList<SellerIdentityDto>>.Success(
            await taxQueryService.GetSellerIdentitiesAsync(ct));
    }
}

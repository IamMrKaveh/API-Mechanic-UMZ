using Application.Purchase.Contracts;
using Application.Purchase.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Purchase.Features.Queries.GetSuppliers;

public sealed record GetSuppliersQuery : IQuery<IReadOnlyList<SupplierDto>>;

public sealed class GetSuppliersHandler(
    IPurchaseQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetSuppliersQuery, IReadOnlyList<SupplierDto>>
{
    public async Task<ServiceResult<IReadOnlyList<SupplierDto>>> Handle(GetSuppliersQuery request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.PurchasePlanning))
            return ServiceResult<IReadOnlyList<SupplierDto>>.Failure("قابلیت برنامه‌ریزی خرید غیرفعال است.");

        return ServiceResult<IReadOnlyList<SupplierDto>>.Success(await queryService.GetSuppliersAsync(ct));
    }
}

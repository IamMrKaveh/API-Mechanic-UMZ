using Application.Purchase.Contracts;
using Application.Purchase.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Purchase.Features.Queries.GetPurchaseOrders;

public sealed record GetPurchaseOrdersQuery : IQuery<IReadOnlyList<PurchaseOrderDto>>;

public sealed class GetPurchaseOrdersHandler(
    IPurchaseQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetPurchaseOrdersQuery, IReadOnlyList<PurchaseOrderDto>>
{
    public async Task<ServiceResult<IReadOnlyList<PurchaseOrderDto>>> Handle(
        GetPurchaseOrdersQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.PurchasePlanning))
            return ServiceResult<IReadOnlyList<PurchaseOrderDto>>.Failure("قابلیت برنامه‌ریزی خرید غیرفعال است.");

        return ServiceResult<IReadOnlyList<PurchaseOrderDto>>.Success(await queryService.GetOrdersAsync(ct));
    }
}

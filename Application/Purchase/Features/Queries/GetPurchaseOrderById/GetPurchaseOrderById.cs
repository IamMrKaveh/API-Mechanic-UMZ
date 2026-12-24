using Application.Purchase.Contracts;
using Application.Purchase.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Purchase.Features.Queries.GetPurchaseOrderById;

public sealed record GetPurchaseOrderByIdQuery(Guid Id) : IQuery<PurchaseOrderDto>;

public sealed class GetPurchaseOrderByIdHandler(
    IPurchaseQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetPurchaseOrderByIdQuery, PurchaseOrderDto>
{
    public async Task<ServiceResult<PurchaseOrderDto>> Handle(GetPurchaseOrderByIdQuery request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.PurchasePlanning))
            return ServiceResult<PurchaseOrderDto>.Failure("قابلیت برنامه‌ریزی خرید غیرفعال است.");

        var order = await queryService.GetOrderByIdAsync(request.Id, ct);

        return order is null
            ? ServiceResult<PurchaseOrderDto>.NotFound("سفارش خرید یافت نشد.")
            : ServiceResult<PurchaseOrderDto>.Success(order);
    }
}

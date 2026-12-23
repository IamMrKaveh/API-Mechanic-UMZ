using Application.Tax.Contracts;
using Application.Tax.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.Features.Queries.GetOrderInvoices;

public sealed record GetOrderInvoicesQuery(Guid OrderId) : IQuery<IReadOnlyList<InvoiceDto>>;

public sealed class GetOrderInvoicesHandler(
    ITaxQueryService taxQueryService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager)
    : IQueryHandler<GetOrderInvoicesQuery, IReadOnlyList<InvoiceDto>>
{
    public async Task<ServiceResult<IReadOnlyList<InvoiceDto>>> Handle(
        GetOrderInvoicesQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<IReadOnlyList<InvoiceDto>>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var invoices = await taxQueryService.GetOrderInvoicesAsync(request.OrderId, ct);

        if (invoices.Count == 0)
            return ServiceResult<IReadOnlyList<InvoiceDto>>.Success([]);

        if (!currentUserService.IsAdmin)
        {
            var owned = await taxQueryService.IsOrderOwnedByAsync(
                request.OrderId,
                currentUserService.UserId,
                ct);

            if (!owned)
                return ServiceResult<IReadOnlyList<InvoiceDto>>.Forbidden("دسترسی به فاکتورهای این سفارش مجاز نیست.");
        }

        return ServiceResult<IReadOnlyList<InvoiceDto>>.Success(invoices);
    }
}

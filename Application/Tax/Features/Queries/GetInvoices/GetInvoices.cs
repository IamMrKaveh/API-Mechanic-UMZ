using Application.Tax.Contracts;
using Application.Tax.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.Features.Queries.GetInvoices;

public sealed record GetInvoicesQuery(
    string? Type,
    string? Status,
    Guid? OrderId,
    int Page,
    int PageSize) : IQuery<PaginatedResult<InvoiceListItemDto>>;

public sealed class GetInvoicesHandler(
    ITaxQueryService taxQueryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetInvoicesQuery, PaginatedResult<InvoiceListItemDto>>
{
    public async Task<ServiceResult<PaginatedResult<InvoiceListItemDto>>> Handle(
        GetInvoicesQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<PaginatedResult<InvoiceListItemDto>>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var invoices = await taxQueryService.GetInvoicesAsync(
            request.Type,
            request.Status,
            request.OrderId,
            request.Page,
            request.PageSize,
            ct);

        return ServiceResult<PaginatedResult<InvoiceListItemDto>>.Success(invoices);
    }
}

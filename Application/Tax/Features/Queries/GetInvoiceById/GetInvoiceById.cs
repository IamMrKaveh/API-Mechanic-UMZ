using Application.Tax.Features.Commands;
using Application.Tax.Features.Shared;
using Domain.Tax.Interfaces;
using Domain.Tax.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.Features.Queries.GetInvoiceById;

public sealed record GetInvoiceByIdQuery(Guid InvoiceId) : IQuery<InvoiceDto>;

public sealed class GetInvoiceByIdHandler(
    IInvoiceRepository invoiceRepository,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager)
    : IQueryHandler<GetInvoiceByIdQuery, InvoiceDto>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(GetInvoiceByIdQuery request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<InvoiceDto>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var invoice = await invoiceRepository.GetByIdWithLinesAsync(InvoiceId.From(request.InvoiceId), ct);
        if (invoice is null)
            return ServiceResult<InvoiceDto>.NotFound("فاکتور یافت نشد.");

        if (!currentUserService.IsAdmin && invoice.BuyerUserId != currentUserService.UserId)
            return ServiceResult<InvoiceDto>.Forbidden("دسترسی به این فاکتور مجاز نیست.");

        return ServiceResult<InvoiceDto>.Success(TaxMapper.ToDto(invoice));
    }
}

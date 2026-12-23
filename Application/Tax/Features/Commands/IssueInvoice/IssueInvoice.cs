using Application.Tax.Features.Shared;
using Application.Tax.Services;
using Domain.Tax.Interfaces;
using Domain.Tax.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.Features.Commands.IssueInvoice;

public sealed record IssueInvoiceCommand(Guid OrderId) : ICommand<InvoiceDto>;

public sealed class IssueInvoiceHandler(
    IInvoiceIssuingService invoiceIssuingService,
    IInvoiceRepository invoiceRepository,
    IFeatureManager featureManager)
    : ICommandHandler<IssueInvoiceCommand, InvoiceDto>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(IssueInvoiceCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<InvoiceDto>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var result = await invoiceIssuingService.IssueForOrderAsync(request.OrderId, ct);
        if (!result.Issued)
            return ServiceResult<InvoiceDto>.Failure(result.Reason ?? "صدور فاکتور انجام نشد.");

        var invoice = await invoiceRepository.GetByOrderIdAsync(request.OrderId, ct);
        if (invoice is null)
            return ServiceResult<InvoiceDto>.NotFound("فاکتور یافت نشد.");

        return ServiceResult<InvoiceDto>.Success(TaxMapper.ToDto(invoice));
    }
}

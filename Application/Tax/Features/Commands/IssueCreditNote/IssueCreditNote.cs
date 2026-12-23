using Application.Tax.Features.Commands;
using Application.Tax.Features.Shared;
using Application.Tax.Services;
using Domain.Tax.Interfaces;
using Domain.Tax.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.Features.Commands.IssueCreditNote;

public sealed record IssueCreditNoteCommand(Guid OrderId, string Reason) : ICommand<InvoiceDto>;

public sealed class IssueCreditNoteHandler(
    IInvoiceIssuingService invoiceIssuingService,
    IInvoiceRepository invoiceRepository,
    IFeatureManager featureManager)
    : ICommandHandler<IssueCreditNoteCommand, InvoiceDto>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(IssueCreditNoteCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<InvoiceDto>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var result = await invoiceIssuingService.IssueCreditNoteAsync(request.OrderId, request.Reason, ct);
        if (!result.Issued)
            return ServiceResult<InvoiceDto>.Failure(result.Reason ?? "صدور صورتحساب اصلاحی انجام نشد.");

        var original = await invoiceRepository.GetByOrderIdAsync(request.OrderId, ct);
        if (original is null)
            return ServiceResult<InvoiceDto>.NotFound("فاکتور اصلی یافت نشد.");

        var creditNotes = await invoiceRepository.ListCreditNotesAsync(original.Id, ct);
        var creditNote = creditNotes.LastOrDefault();
        if (creditNote is null)
            return ServiceResult<InvoiceDto>.NotFound("صورتحساب اصلاحی یافت نشد.");

        return ServiceResult<InvoiceDto>.Success(TaxMapper.ToDto(creditNote));
    }
}

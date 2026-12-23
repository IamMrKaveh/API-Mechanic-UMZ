using Application.Tax.Features.Shared;
using Domain.Tax.Interfaces;
using Domain.Tax.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Tax.Features.Commands.SubmitInvoice;

public sealed record SubmitInvoiceCommand(Guid InvoiceId) : ICommand<InvoiceDto>;

public sealed class SubmitInvoiceHandler(
    IInvoiceRepository invoiceRepository,
    ITaxAuthorityClient taxAuthorityClient,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<SubmitInvoiceCommand, InvoiceDto>
{
    public async Task<ServiceResult<InvoiceDto>> Handle(SubmitInvoiceCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<InvoiceDto>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var invoice = await invoiceRepository.GetByIdWithLinesAsync(InvoiceId.From(request.InvoiceId), ct);
        if (invoice is null)
            return ServiceResult<InvoiceDto>.NotFound("فاکتور یافت نشد.");

        var now = dateTimeProvider.UtcNow;
        var result = await taxAuthorityClient.SubmitAsync(invoice, ct);

        if (result.IsAccepted)
        {
            invoice.MarkAccepted(now);
        }
        else if (!string.IsNullOrWhiteSpace(result.Reference))
        {
            invoice.MarkSubmitted(result.Reference!, now);
        }
        else if (result.IsRetryable)
        {
            invoice.MarkSubmissionFailed(result.Error ?? "ارسال به سازمان امور مالیاتی ناموفق بود.");
        }
        else
        {
            invoice.MarkRejected(result.Error ?? "سازمان امور مالیاتی فاکتور را رد کرد.", now);
        }

        invoiceRepository.Update(invoice);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<InvoiceDto>.Success(TaxMapper.ToDto(invoice));
    }
}

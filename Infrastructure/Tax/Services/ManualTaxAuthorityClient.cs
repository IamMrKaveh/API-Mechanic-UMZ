using Domain.Tax.Aggregates;
using Domain.Tax.Interfaces;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Tax.Services;

public sealed class ManualTaxAuthorityClient(ILogger<ManualTaxAuthorityClient> logger) : ITaxAuthorityClient
{
    public Task<TaxAuthoritySubmissionResult> SubmitAsync(
        Invoice invoice,
        CancellationToken ct = default)
    {
        logger.LogInformation(
            "Invoice {InvoiceNumber} is queued for manual submission to the tax authority.",
            invoice.InvoiceNumber);

        return Task.FromResult(new TaxAuthoritySubmissionResult(
            IsAccepted: false,
            IsRetryable: true,
            Reference: null,
            Error: "ارسال خودکار به سازمان امور مالیاتی پیاده‌سازی نشده است؛ خروجی ساختاریافته را دستی ارسال کنید."));
    }
}

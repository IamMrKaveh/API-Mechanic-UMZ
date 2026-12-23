using Application.Tax.Contracts;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.Features.Queries.ExportInvoice;

public sealed record ExportInvoiceQuery(Guid InvoiceId) : IQuery<string>;

public sealed class ExportInvoiceHandler(
    ITaxQueryService taxQueryService,
    IFeatureManager featureManager)
    : IQueryHandler<ExportInvoiceQuery, string>
{
    public async Task<ServiceResult<string>> Handle(ExportInvoiceQuery request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<string>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var export = await taxQueryService.ExportInvoiceAsync(request.InvoiceId, ct);

        if (export is null)
            return ServiceResult<string>.NotFound("فاکتور یافت نشد.");

        return ServiceResult<string>.Success(export);
    }
}

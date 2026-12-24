using Domain.Purchase.Entities;
using Domain.Purchase.Interfaces;
using Domain.Purchase.ValueObjects;
using Domain.Variant.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Purchase.Features.Commands.AssignVariantSupplier;

public sealed record AssignVariantSupplierCommand(Guid VariantId, Guid SupplierId) : ICommand;

public sealed class AssignVariantSupplierHandler(
    IPurchaseRepository repository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<AssignVariantSupplierCommand>
{
    public async Task<ServiceResult> Handle(AssignVariantSupplierCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.PurchasePlanning))
            return ServiceResult.Failure("قابلیت برنامه‌ریزی خرید غیرفعال است.");

        var supplier = await repository.GetSupplierByIdAsync(SupplierId.From(request.SupplierId), ct);
        if (supplier is null)
            return ServiceResult.NotFound("تأمین‌کننده یافت نشد.");

        var variantId = VariantId.From(request.VariantId);
        var links = await repository.ListVariantSuppliersAsync(request.VariantId, ct);
        var now = dateTimeProvider.UtcNow;

        foreach (var link in links.Where(l => l.IsPrimary))
        {
            link.SetPrimary(false);
            repository.UpdateVariantSupplier(link);
        }

        var existing = links.FirstOrDefault(l => l.SupplierId == supplier.Id);
        if (existing is not null)
        {
            existing.SetPrimary(true);
            repository.UpdateVariantSupplier(existing);
        }
        else
        {
            await repository.AddVariantSupplierAsync(
                SupplierVariant.Create(supplier.Id, variantId, true, now),
                ct);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }
}

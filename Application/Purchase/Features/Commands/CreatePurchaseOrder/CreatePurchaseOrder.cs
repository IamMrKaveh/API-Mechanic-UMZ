using Application.Purchase.Features.Shared;
using Domain.Inventory.ValueObjects;
using Domain.Purchase.Aggregates;
using Domain.Purchase.Interfaces;
using Domain.Purchase.ValueObjects;
using Domain.Variant.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Purchase.Features.Commands.CreatePurchaseOrder;

public sealed record PurchaseOrderLineInput(Guid VariantId, int Quantity);

public sealed record CreatePurchaseOrderCommand(
    Guid SupplierId,
    Guid? WarehouseId,
    string? Note,
    IReadOnlyList<PurchaseOrderLineInput> Lines) : ICommand<PurchaseOrderDto>;

public sealed class CreatePurchaseOrderHandler(
    IPurchaseRepository repository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CreatePurchaseOrderCommand, PurchaseOrderDto>
{
    public async Task<ServiceResult<PurchaseOrderDto>> Handle(CreatePurchaseOrderCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.PurchasePlanning))
            return ServiceResult<PurchaseOrderDto>.Failure("قابلیت برنامه‌ریزی خرید غیرفعال است.");

        var supplier = await repository.GetSupplierByIdAsync(SupplierId.From(request.SupplierId), ct);
        if (supplier is null)
            return ServiceResult<PurchaseOrderDto>.NotFound("تأمین‌کننده یافت نشد.");

        if (!supplier.IsActive)
            return ServiceResult<PurchaseOrderDto>.Failure("تأمین‌کننده غیرفعال است.", ErrorType.BusinessRule);

        PurchaseOrder order;
        try
        {
            order = PurchaseOrder.Create(
                supplier.Id,
                request.WarehouseId.HasValue ? WarehouseId.From(request.WarehouseId.Value) : null,
                request.Lines.Select(l => (VariantId.From(l.VariantId), l.Quantity)),
                request.Note,
                dateTimeProvider.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<PurchaseOrderDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        await repository.AddOrderAsync(order, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<PurchaseOrderDto>.Success(PurchaseMapper.ToDto(order, supplier.Name));
    }
}

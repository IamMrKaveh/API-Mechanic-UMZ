using Application.Purchase.Features.Commands.CreatePurchaseOrder;
using Application.Purchase.Features.Shared;
using Domain.Purchase.Interfaces;
using Domain.Purchase.ValueObjects;
using Domain.Variant.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Purchase.Features.Commands.UpdatePurchaseOrderLines;

public sealed record UpdatePurchaseOrderLinesCommand(
    Guid Id,
    IReadOnlyList<PurchaseOrderLineInput> Lines) : ICommand<PurchaseOrderDto>;

public sealed class UpdatePurchaseOrderLinesHandler(
    IPurchaseRepository repository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<UpdatePurchaseOrderLinesCommand, PurchaseOrderDto>
{
    public async Task<ServiceResult<PurchaseOrderDto>> Handle(
        UpdatePurchaseOrderLinesCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.PurchasePlanning))
            return ServiceResult<PurchaseOrderDto>.Failure("قابلیت برنامه‌ریزی خرید غیرفعال است.");

        var order = await repository.GetOrderByIdAsync(PurchaseOrderId.From(request.Id), ct);
        if (order is null)
            return ServiceResult<PurchaseOrderDto>.NotFound("سفارش خرید یافت نشد.");

        try
        {
            order.UpdateLines(
                request.Lines.Select(l => (VariantId.From(l.VariantId), l.Quantity)),
                dateTimeProvider.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<PurchaseOrderDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        repository.UpdateOrder(order);
        await unitOfWork.SaveChangesAsync(ct);

        var supplier = await repository.GetSupplierByIdAsync(order.SupplierId, ct);

        return ServiceResult<PurchaseOrderDto>.Success(PurchaseMapper.ToDto(order, supplier?.Name ?? string.Empty));
    }
}

using Application.Inventory.Contracts;
using Application.Purchase.Features.Shared;
using Domain.Inventory.ValueObjects;
using Domain.Purchase.Interfaces;
using Domain.Purchase.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Purchase.Features.Commands.ReceivePurchaseOrder;

public sealed record ReceivePurchaseOrderCommand(Guid Id, Guid? WarehouseId) : ICommand<PurchaseOrderDto>;

public sealed class ReceivePurchaseOrderHandler(
    IPurchaseRepository repository,
    IInventoryService inventoryService,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<ReceivePurchaseOrderCommand, PurchaseOrderDto>
{
    public async Task<ServiceResult<PurchaseOrderDto>> Handle(
        ReceivePurchaseOrderCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.PurchasePlanning))
            return ServiceResult<PurchaseOrderDto>.Failure("قابلیت برنامه‌ریزی خرید غیرفعال است.");

        var order = await repository.GetOrderByIdAsync(PurchaseOrderId.From(request.Id), ct);
        if (order is null)
            return ServiceResult<PurchaseOrderDto>.NotFound("سفارش خرید یافت نشد.");

        var warehouseId = request.WarehouseId.HasValue
            ? WarehouseId.From(request.WarehouseId.Value)
            : order.WarehouseId;

        if (warehouseId is null)
            return ServiceResult<PurchaseOrderDto>.Failure("انبار دریافت باید مشخص شود.", ErrorType.BusinessRule);

        if (order.Status != Domain.Purchase.Enums.PurchaseOrderStatus.Pending)
            return ServiceResult<PurchaseOrderDto>.Failure("سفارش خرید در وضعیت فعلی قابل دریافت نیست.", ErrorType.BusinessRule);

        var userId = UserId.From(currentUserService.UserId ?? Guid.Empty);
        var now = dateTimeProvider.UtcNow;
        var reference = order.Id.Value.ToString();
        var reason = $"دریافت سفارش خرید {reference}";

        var outcome = await unitOfWork.ExecuteTransactionAsync(
            async token =>
            {
                foreach (var line in order.Lines)
                {
                    var receive = await inventoryService.ReceiveStockAsync(
                        line.VariantId,
                        StockQuantity.Create(line.Quantity),
                        userId,
                        warehouseId,
                        reason,
                        reference,
                        token);

                    if (receive.IsFailure)
                        return receive;
                }

                return ServiceResult.Success();
            },
            result => result.IsSuccess,
            ct);

        if (outcome.IsFailure)
            return ServiceResult<PurchaseOrderDto>.Failure(outcome.Error);

        order.Receive(warehouseId, now);
        repository.UpdateOrder(order);
        await unitOfWork.SaveChangesAsync(ct);

        var supplier = await repository.GetSupplierByIdAsync(order.SupplierId, ct);

        return ServiceResult<PurchaseOrderDto>.Success(PurchaseMapper.ToDto(order, supplier?.Name ?? string.Empty));
    }
}

using Domain.Inventory.Interfaces;
using Domain.Inventory.Services;
using Domain.Inventory.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Inventory.Features.Commands.ReconcileStock;

public class ReconcileStockHandler(
    IInventoryRepository inventoryRepository,
    IAuditService auditService,
    ICurrentUserService currentUserService,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<ReconcileStockCommand>
{
    public async Task<ServiceResult> Handle(ReconcileStockCommand request, CancellationToken ct)
    {
        var variantId = VariantId.From(request.VariantId);
        var userId = UserId.From(currentUserService.UserId!.Value);

        var inventoryResult = await (inventoryRepository.GetByVariantIdWithLedgerAsync(variantId, ct)).OrNotFoundAsync("موجودی یافت نشد.");
        if (inventoryResult.IsFailure) return inventoryResult.Error;
        var inventory = inventoryResult.Value;

        // The ledger is the source of truth: expected stock is the sum of
        // all ledger deltas for this variant (opening StockIn included).
        var calculatedStock = Math.Max(0, inventory.LedgerEntries.Sum(e => e.QuantityDelta));
        var stock = StockQuantity.Create(calculatedStock);

        var result = InventoryDomainService.Reconcile(inventory, stock, userId, dateTimeProvider.UtcNow);

        if (result.IsFailure)
            return ServiceResult.Failure(result.Error);

        inventoryRepository.Update(inventory);

        await auditService.LogInventoryEventAsync(
            variantId,
            "ReconcileStock",
            $"انبارگردانی: موجودی محاسبه‌شده {calculatedStock} واحد",
            userId);

        return ServiceResult.Success();
    }
}

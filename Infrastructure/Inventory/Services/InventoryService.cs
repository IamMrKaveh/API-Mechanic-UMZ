using Application.Common.Exceptions;
using Domain.Inventory.Interfaces;
using Domain.Inventory.ValueObjects;
using Domain.Order.Interfaces;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;
using Microsoft.EntityFrameworkCore;
using SharedKernel.Abstractions.Interfaces;

namespace Infrastructure.Inventory.Services;

public sealed class InventoryService(
    IInventoryRepository inventoryRepository,
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IAuditService auditService,
    IDateTimeProvider dateTimeProvider) : IInventoryService
{
    public async Task<ServiceResult> ReserveStockAsync(
        VariantId variantId,
        StockQuantity quantity,
        string referenceNumber,
        OrderItemId? orderItemId = null,
        CancellationToken ct = default)
    {
        var inventory = await inventoryRepository.GetByVariantIdAsync(variantId, ct);
        if (inventory is null)
            return ServiceResult.NotFound($"موجودی واریانت {variantId.Value} یافت نشد.");

        var result = inventory.ReserveStock(quantity, referenceNumber, dateTimeProvider.UtcNow, orderItemId);
        if (result.IsFailure)
            return ServiceResult.Failure(result.Error);

        inventoryRepository.Update(inventory);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult.Success();
        }
        catch (Exception ex) when (ex is ConcurrencyException or DbUpdateConcurrencyException)
        {
            return ServiceResult.Failure("تداخل همزمانی - لطفاً دوباره تلاش کنید.");
        }
    }

    public async Task<ServiceResult> ReserveStockForOrderAsync(
        IReadOnlyCollection<StockReservationRequest> items,
        string referenceNumber,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(items);

        var reserved = new List<StockReservationRequest>();

        foreach (var item in items)
        {
            var inventory = await inventoryRepository.GetByVariantIdAsync(item.VariantId, ct);
            if (inventory is null)
            {
                await ReleaseReservationsAsync(reserved, referenceNumber, ct);
                return ServiceResult.NotFound($"موجودی واریانت {item.VariantId.Value} یافت نشد.");
            }

            var result = inventory.ReserveStock(
                item.Quantity, referenceNumber, dateTimeProvider.UtcNow, item.OrderItemId);

            if (result.IsFailure)
            {
                await ReleaseReservationsAsync(reserved, referenceNumber, ct);
                return ServiceResult.Failure(result.Error);
            }

            inventoryRepository.Update(inventory);
            reserved.Add(item);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult.Success();
        }
        catch (Exception ex) when (ex is ConcurrencyException or DbUpdateConcurrencyException)
        {
            return ServiceResult.Failure("تداخل همزمانی - لطفاً دوباره تلاش کنید.");
        }
    }

    /// <summary>
    /// Releases the reservations that were already taken in this call, so a
    /// partial reservation never survives a failed one.
    /// </summary>
    private async Task ReleaseReservationsAsync(
        IReadOnlyCollection<StockReservationRequest> reserved,
        string referenceNumber,
        CancellationToken ct)
    {
        foreach (var item in reserved)
        {
            var inventory = await inventoryRepository.GetByVariantIdWithLedgerAsync(item.VariantId, ct);
            if (inventory is null)
                continue;

            inventory.ReleaseReservation(
                item.Quantity, referenceNumber, dateTimeProvider.UtcNow, "رزرو ناموفق سفارش");

            inventoryRepository.Update(inventory);
        }

        if (reserved.Count > 0)
            await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<ServiceResult> ReleaseReservationAsync(
        VariantId variantId,
        StockQuantity quantity,
        string referenceNumber,
        string? reason = null,
        CancellationToken ct = default)
    {
        var inventory = await inventoryRepository.GetByVariantIdWithLedgerAsync(variantId, ct);
        if (inventory is null)
            return ServiceResult.NotFound($"موجودی واریانت {variantId.Value} یافت نشد.");

        var result = inventory.ReleaseReservation(quantity, referenceNumber, dateTimeProvider.UtcNow, reason);
        if (result.IsFailure)
            return ServiceResult.Failure(result.Error);

        inventoryRepository.Update(inventory);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult.Success();
        }
        catch (Exception ex) when (ex is ConcurrencyException or DbUpdateConcurrencyException)
        {
            return ServiceResult.Failure("تداخل همزمانی - لطفاً دوباره تلاش کنید.");
        }
    }

    public async Task<ServiceResult> AdjustStockAsync(
        VariantId variantId,
        StockQuantity quantityChange,
        UserId userId,
        string reason,
        CancellationToken ct = default)
    {
        var inventory = await inventoryRepository.GetByVariantIdAsync(variantId, ct);
        if (inventory is null)
            return ServiceResult.NotFound($"موجودی واریانت {variantId.Value} یافت نشد.");

        var result = inventory.AdjustStock(quantityChange, userId, reason, dateTimeProvider.UtcNow);
        if (result.IsFailure)
            return ServiceResult.Failure(result.Error);

        inventoryRepository.Update(inventory);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult.Success();
        }
        catch (Exception ex) when (ex is ConcurrencyException or DbUpdateConcurrencyException)
        {
            return ServiceResult.Failure("تداخل همزمانی - لطفاً دوباره تلاش کنید.");
        }
    }

    public async Task<ServiceResult> ReceiveStockAsync(
        VariantId variantId,
        StockQuantity quantity,
        UserId userId,
        WarehouseId? warehouseId,
        string reason,
        string? referenceNumber,
        CancellationToken ct = default)
    {
        var inventory = await inventoryRepository.GetByVariantIdAsync(variantId, ct);
        if (inventory is null)
            return ServiceResult.NotFound($"موجودی واریانت {variantId.Value} یافت نشد.");

        var result = inventory.IncreaseStock(
            quantity.Value,
            reason,
            dateTimeProvider.UtcNow,
            userId,
            referenceNumber,
            warehouseId);
        if (result.IsFailure)
            return ServiceResult.Failure(result.Error);

        inventoryRepository.Update(inventory);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult.Success();
        }
        catch (Exception ex) when (ex is ConcurrencyException or DbUpdateConcurrencyException)
        {
            return ServiceResult.Failure("تداخل همزمانی - لطفاً دوباره تلاش کنید.");
        }
    }

    public async Task<ServiceResult> ReturnStockForOrderAsync(
        OrderId orderId,
        Guid adminUserId,
        string reason,
        CancellationToken ct = default)
    {
        var order = await orderRepository.FindByIdAsync(orderId, ct);
        if (order is null)
            return ServiceResult.NotFound("سفارش یافت نشد");

        var adminUserIdVo = UserId.From(adminUserId);

        foreach (var item in order.OrderItems)
        {
            var inventory = await inventoryRepository.GetByVariantIdAsync(item.VariantId, ct);
            if (inventory is null || inventory.IsUnlimited) continue;

            var quantity = StockQuantity.Create(item.Quantity);
            var result = inventory.ReturnStock(quantity, reason, dateTimeProvider.UtcNow, adminUserIdVo);

            if (result.IsSuccess)
                inventoryRepository.Update(inventory);
            else
                await auditService.LogWarningAsync(
                    $"Return stock failed for variant {item.VariantId.Value}: {result.Error.Message}", ct);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult.Success();
        }
        catch (Exception)
        {
            await auditService.LogErrorAsync($"Failed to return stock for order {orderId.Value}", ct);
            return ServiceResult.Failure("خطا در مرجوعی موجودی سفارش.");
        }
    }

    public async Task<ServiceResult> RollbackReservationsAsync(
        string referenceNumber,
        CancellationToken ct = default)
    {
        var inventories = await GetInventoriesByReferenceAsync(referenceNumber, ct);

        ServiceResult? mismatch = null;

        foreach (var inventory in inventories)
        {
            var reservedQty = inventory.GetOutstandingReservationQuantity(referenceNumber);
            if (reservedQty <= 0) continue;

            var quantity = StockQuantity.Create(reservedQty);
            var result = inventory.ReleaseReservation(quantity, referenceNumber, dateTimeProvider.UtcNow, "آزادسازی خودکار رزرو");

            if (result.IsSuccess)
            {
                inventoryRepository.Update(inventory);
                continue;
            }

            if (result.Error.Code == "Inventory.ReservationMismatch")
            {
                inventory.MarkReservationReviewRequired(referenceNumber, dateTimeProvider.UtcNow, result.Error.Message);
                inventoryRepository.Update(inventory);
                await auditService.LogWarningAsync(
                    $"Reservation reference {referenceNumber} requires manual review: {result.Error.Message}", ct);
                mismatch ??= result;
                continue;
            }

            await auditService.LogWarningAsync(
                $"Failed to release reservation of reference {referenceNumber}: {result.Error.Message}", ct);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return mismatch is null ? ServiceResult.Success() : ServiceResult.Failure(mismatch.Error);
        }
        catch (Exception ex)
        {
            await auditService.LogErrorAsync(
                $"Failed to save rollback of reservations for reference {referenceNumber}: {ex.Message}", ct);
            return ServiceResult.Failure("خطا در آزادسازی رزروها.");
        }
    }

    private async Task<IEnumerable<Domain.Inventory.Aggregates.Inventory>> GetInventoriesByReferenceAsync(
        string referenceNumber, CancellationToken ct)
    {
        var entries = await inventoryRepository
            .GetByReferenceNumberAsync(referenceNumber, ct);
        return entries.Where(i => i.LedgerEntries
            .Any(e => e.ReferenceNumber == referenceNumber));
    }

}
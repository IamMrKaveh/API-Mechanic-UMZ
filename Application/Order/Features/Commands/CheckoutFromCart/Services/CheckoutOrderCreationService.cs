using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Application.Order.Features.Shared;
using Domain.Discount.Interfaces;
using Domain.Discount.ValueObjects;
using Domain.Order.Interfaces;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Order.Features.Commands.CheckoutFromCart.Services;

public sealed class CheckoutOrderCreationService(
    IOrderRepository orderRepository,
    IDiscountRepository discountRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICheckoutOrderCreationService
{
    public async Task<ServiceResult<CheckoutResultDto>> CreateAsync(
        Guid userId,
        ReceiverInfo receiverInfo,
        DeliveryAddress deliveryAddress,
        IReadOnlyCollection<OrderItemSnapshot> items,
        Money shippingCost,
        Money discountAmount,
        Guid? discountCodeId,
        Guid idempotencyKey,
        CancellationToken ct)
    {
        if (await orderRepository.ExistsByIdempotencyKeyAsync(idempotencyKey, ct))
            return ServiceResult<CheckoutResultDto>.Conflict("سفارش قبلاً ثبت شده است.");

        Domain.Discount.Aggregates.DiscountCode? discount = null;
        if (discountCodeId.HasValue)
        {
            discount = await discountRepository.GetByIdWithUsagesAsync(
                DiscountCodeId.From(discountCodeId.Value), ct);
            if (discount is null)
                return ServiceResult<CheckoutResultDto>.NotFound("کد تخفیف یافت نشد.");
        }

        var orderId = OrderId.NewId();
        var order = Domain.Order.Aggregates.Order.Place(
            orderId,
            UserId.From(userId),
            receiverInfo,
            deliveryAddress,
            shippingCost,
            discountAmount,
            discountCodeId.HasValue ? DiscountCodeId.From(discountCodeId.Value) : null,
            [.. items],
            idempotencyKey,
            dateTimeProvider.Today);

        orderRepository.Add(order);

        if (discount is not null)
        {
            discount.RecordUsage(
                UserId.From(userId),
                orderId,
                discountAmount,
                dateTimeProvider.UtcNow);
            discountRepository.Update(discount);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<CheckoutResultDto>.Success(new CheckoutResultDto
        {
            OrderId = orderId.Value,
            OrderNumber = order.OrderNumber.Value,
            FinalAmount = order.FinalAmount.Amount
        });
    }
}
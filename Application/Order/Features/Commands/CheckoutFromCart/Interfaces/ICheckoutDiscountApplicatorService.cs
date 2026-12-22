using Domain.Order.ValueObjects;

namespace Application.Order.Features.Commands.CheckoutFromCart.Interfaces;

public interface ICheckoutDiscountApplicatorService
{
    Task<ServiceResult<(Money DiscountAmount, Guid? DiscountCodeId)>> ApplyAsync(
    string? discountCode,
    Money orderAmount,
    Guid userId,
    IReadOnlyCollection<OrderItemSnapshot> items,
    CancellationToken ct);
}
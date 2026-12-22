using Application.Campaign.Contracts;
using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Domain.Order.ValueObjects;

namespace Application.Order.Features.Commands.CheckoutFromCart.Services;

public sealed class CheckoutPriceValidatorService(
    IEffectivePriceResolver effectivePriceResolver)
    : ICheckoutPriceValidatorService
{
    public async Task<ServiceResult> ValidateAsync(
        IReadOnlyCollection<OrderItemSnapshot> items, CancellationToken ct)
    {
        if (items.Count == 0)
            return ServiceResult.Success();

        var effectivePrices = await effectivePriceResolver.ResolveAsync(
            items.Select(item => item.VariantId).ToList(),
            userId: null,
            ct);

        foreach (var item in items)
        {
            if (!effectivePrices.TryGetValue(item.VariantId, out var effective))
                continue;

            if (Math.Abs(effective.UnitPrice - item.UnitPrice.Amount) > 1)
                return ServiceResult.Failure(
                    $"قیمت محصول {item.ProductName} تغییر کرده است. لطفاً سبد خرید را بروزرسانی کنید.");
        }

        return ServiceResult.Success();
    }
}
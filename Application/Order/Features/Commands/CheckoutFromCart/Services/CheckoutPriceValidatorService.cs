using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Domain.Order.ValueObjects;
using Domain.Variant.Interfaces;

namespace Application.Order.Features.Commands.CheckoutFromCart.Services;

public sealed class CheckoutPriceValidatorService(IVariantRepository variantRepository)
    : ICheckoutPriceValidatorService
{
    public async Task<ServiceResult> ValidateAsync(
        IReadOnlyCollection<OrderItemSnapshot> items, CancellationToken ct)
    {
        foreach (var item in items)
        {
            var variant = await variantRepository.GetByIdAsync(item.VariantId, ct);
            if (variant is null) continue;

            if (Math.Abs(variant.SellingPrice.Amount - item.UnitPrice.Amount) > 1)
                return ServiceResult.Failure(
                    $"قیمت محصول {item.ProductName} تغییر کرده است. لطفاً سبد خرید را بروزرسانی کنید.");
        }

        return ServiceResult.Success();
    }
}
using Application.Campaign.Contracts;
using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Domain.Cart.Interfaces;
using Domain.Cart.ValueObjects;
using Domain.Order.ValueObjects;

namespace Application.Order.Features.Commands.CheckoutFromCart.Services;

public sealed class CheckoutCartItemBuilderService(
    ICartRepository cartRepository,
    IEffectivePriceResolver effectivePriceResolver)
    : ICheckoutCartItemBuilderService
{
    public async Task<ServiceResult<CheckoutCartItemsResult>> BuildAsync(
        Guid cartId,
        Guid userId,
        CancellationToken ct)
    {
        var cart = await cartRepository.FindByIdAsync(CartId.From(cartId), ct);
        if (cart is null)
            return ServiceResult<CheckoutCartItemsResult>.NotFound("سبد خرید یافت نشد.");

        if (cart.UserId!.Value != userId)
            return ServiceResult<CheckoutCartItemsResult>.Forbidden("دسترسی ممنوع.");

        if (cart.IsEmpty)
            return ServiceResult<CheckoutCartItemsResult>.Failure("سبد خرید خالی است.");

        var effectivePrices = await effectivePriceResolver.ResolveAsync(
            cart.CartItems.Select(item => item.VariantId).ToList(),
            userId,
            ct);

        var snapshots = cart.CartItems.Select(item =>
        {
            Guid? campaignId = null;
            if (effectivePrices.TryGetValue(item.VariantId, out var effective)
                && effective.HasCampaign
                && Math.Abs(effective.UnitPrice - item.SellingPrice.Amount) <= 1)
            {
                campaignId = effective.CampaignId;
            }

            return OrderItemSnapshot.Create(
                item.VariantId,
                item.ProductId,
                item.ProductName,
                item.VariantSku,
                item.SellingPrice,
                item.Quantity,
                campaignId);
        }).ToList();

        var subtotal = cart.TotalAmount.Amount;

        return ServiceResult<CheckoutCartItemsResult>.Success(
            new CheckoutCartItemsResult(snapshots, subtotal));
    }
}

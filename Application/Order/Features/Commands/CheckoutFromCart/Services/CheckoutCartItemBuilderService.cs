using Application.Campaign.Contracts;
using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Application.Tax.Contracts;
using Domain.Cart.Interfaces;
using Domain.Cart.ValueObjects;
using Domain.Order.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Order.Features.Commands.CheckoutFromCart.Services;

public sealed class CheckoutCartItemBuilderService(
    ICartRepository cartRepository,
    IEffectivePriceResolver effectivePriceResolver,
    ITaxResolutionService taxResolutionService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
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

        var taxEnabled = await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice);
        var now = dateTimeProvider.UtcNow;

        var snapshots = new List<OrderItemSnapshot>(cart.CartItems.Count);

        foreach (var item in cart.CartItems)
        {
            Guid? campaignId = null;
            if (effectivePrices.TryGetValue(item.VariantId, out var effective)
                && effective.HasCampaign
                && Math.Abs(effective.UnitPrice - item.SellingPrice.Amount) <= 1)
            {
                campaignId = effective.CampaignId;
            }

            string? taxCategoryName = null;
            decimal taxPercentage = 0m;
            Money? taxAmount = null;

            if (taxEnabled)
            {
                var lineTotal = item.SellingPrice.Multiply(item.Quantity);
                var resolved = await taxResolutionService.ResolveAsync(
                    item.ProductId,
                    lineTotal.Amount,
                    now,
                    ct);

                taxCategoryName = resolved.TaxCategoryName;
                taxPercentage = resolved.Percentage;
                taxAmount = Money.Create(resolved.TaxAmount, item.SellingPrice.Currency);
            }

            snapshots.Add(OrderItemSnapshot.Create(
                item.VariantId,
                item.ProductId,
                item.ProductName,
                item.VariantSku,
                item.SellingPrice,
                item.Quantity,
                campaignId,
                taxCategoryName,
                taxPercentage,
                taxAmount));
        }

        var subtotal = cart.TotalAmount.Amount;

        return ServiceResult<CheckoutCartItemsResult>.Success(
            new CheckoutCartItemsResult(snapshots, subtotal));
    }
}

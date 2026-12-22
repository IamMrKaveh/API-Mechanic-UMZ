using Application.Campaign.Contracts;
using Domain.Cart.Interfaces;
using Domain.Cart.ValueObjects;
using Domain.Inventory.Interfaces;
using Domain.Product.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.Interfaces;
using Domain.Variant.ValueObjects;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Cart.Features.Commands.AddItemToCart;

public class AddItemToCartHandler(
    ICartRepository cartRepository,
    IVariantRepository variantRepository,
    IInventoryRepository inventoryRepository,
    IEffectivePriceResolver effectivePriceResolver,
    ICurrentUserService currentUserService,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<AddItemToCartCommand>
{
    public async Task<ServiceResult> Handle(AddItemToCartCommand request, CancellationToken ct)
    {
        var variantId = VariantId.From(request.VariantId);
        var variantResult = await (variantRepository.GetWithProductAsync(variantId, ct)).OrNotFoundAsync("واریانت یافت نشد.");
        if (variantResult.IsFailure) return variantResult.Error;
        var variant = variantResult.Value;

        if (!variant.IsActive)
            return ServiceResult.Failure("واریانت غیرفعال است.");

        var inventory = await inventoryRepository.GetByVariantIdAsync(variantId, ct);
        if (inventory is null || !inventory.CanFulfill(request.Quantity))
            return ServiceResult.Failure("موجودی کافی نیست.");

        Domain.Cart.Aggregates.Cart? cart;
        var isNewCart = false;
        var now = dateTimeProvider.UtcNow;

        if (currentUserService.UserId.HasValue)
        {
            var userId = UserId.From(currentUserService.UserId.Value);
            cart = await cartRepository.FindByUserIdAsync(userId, ct);

            if (cart is null)
            {
                cart = Domain.Cart.Aggregates.Cart.CreateForUser(userId, now);
                cartRepository.Add(cart);
                isNewCart = true;
            }
        }
        else if (!string.IsNullOrWhiteSpace(currentUserService.GuestToken))
        {
            var guestToken = GuestToken.Create(currentUserService.GuestToken);
            cart = await cartRepository.FindByGuestTokenAsync(guestToken, ct);

            if (cart is null)
            {
                cart = Domain.Cart.Aggregates.Cart.CreateForGuest(guestToken, now);
                cartRepository.Add(cart);
                isNewCart = true;
            }
        }
        else
        {
            return ServiceResult.Failure("کاربر یا توکن مهمان الزامی است.");
        }

        var productName = variant.Product.Name;
        var effectivePrices = await effectivePriceResolver.ResolveAsync(
            [variantId],
            currentUserService.UserId,
            ct);
        var unitPrice = effectivePrices.TryGetValue(variantId, out var effective)
            ? Money.FromDecimal(effective.UnitPrice, variant.SellingPrice.Currency)
            : variant.SellingPrice;

        cart.AddItem(variantId, variant.ProductId, productName, variant.Sku, unitPrice, variant.OriginalPrice, request.Quantity, now);

        if (!isNewCart)
            cartRepository.Update(cart);

        return ServiceResult.Success();
    }
}
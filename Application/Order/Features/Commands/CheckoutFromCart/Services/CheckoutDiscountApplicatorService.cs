using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Domain.Campaign.Interfaces;
using Domain.Campaign.ValueObjects;
using Domain.Discount.Interfaces;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Order.Features.Commands.CheckoutFromCart.Services;

public sealed class CheckoutDiscountApplicatorService(
    IDiscountRepository discountRepository,
    ICampaignRepository campaignRepository,
    IAuditService auditService,
    IDateTimeProvider dateTimeProvider) : ICheckoutDiscountApplicatorService
{
    public async Task<ServiceResult<(Money DiscountAmount, Guid? DiscountCodeId)>> ApplyAsync(
        string? discountCode,
        Money orderAmount,
        Guid userId,
        IReadOnlyCollection<OrderItemSnapshot> items,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(discountCode))
            return ServiceResult<(Money, Guid?)>.Success((Money.Zero(orderAmount.Currency), null));

        var campaignIds = items
            .Where(item => item.CampaignId.HasValue)
            .Select(item => item.CampaignId!.Value)
            .Distinct()
            .ToList();

        foreach (var campaignId in campaignIds)
        {
            var campaign = await campaignRepository.GetByIdAsync(CampaignId.From(campaignId), ct);
            if (campaign is not null && !campaign.AllowDiscountCodes)
                return ServiceResult<(Money, Guid?)>.Failure(
                    "کد تخفیف با کمپین این محصول قابل جمع نیست.");
        }

        var discount = await discountRepository.GetByCodeAsync(discountCode, ct);
        if (discount is null)
            return ServiceResult<(Money, Guid?)>.NotFound("کد تخفیف یافت نشد.");

        var validation = discount.ValidateForApplication(orderAmount, dateTimeProvider.UtcNow);
        if (!validation.IsValid)
            return ServiceResult<(Money, Guid?)>.Failure(validation.FailureReason!);

        var discountAmount = discount.CalculateDiscount(orderAmount);

        await auditService.LogSystemEventAsync(
            "CheckoutDiscountApplied",
            $"Discount {discountCode} applied during checkout",
            ct);

        return ServiceResult<(Money, Guid?)>.Success((discountAmount, discount.Id.Value));
    }
}
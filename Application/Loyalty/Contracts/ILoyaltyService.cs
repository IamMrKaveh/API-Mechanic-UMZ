using Application.Loyalty.Features.Shared;

namespace Application.Loyalty.Contracts;

public interface ILoyaltyService
{
    Task<ServiceResult> EarnForOrderAsync(
        Guid orderId,
        Guid userId,
        decimal eligibleAmount,
        CancellationToken ct = default);

    Task<ServiceResult> ReleaseForOrderAsync(Guid orderId, CancellationToken ct = default);

    Task<ServiceResult<LoyaltyRedemptionPreview>> PreviewRedemptionAsync(
        Guid userId,
        int requestedPoints,
        decimal amountAfterDiscounts,
        CancellationToken ct = default);

    Task<ServiceResult<int>> RedeemAsync(
        Guid userId,
        Guid orderId,
        int requestedPoints,
        decimal amountAfterDiscounts,
        CancellationToken ct = default);

    Task<ServiceResult> ReleaseRedemptionAsync(Guid orderId, CancellationToken ct = default);

    Task<ServiceResult> ReverseForOrderAsync(Guid orderId, decimal ratio, CancellationToken ct = default);

    Task<ServiceResult> ExpireAsync(Guid userId, CancellationToken ct = default);

    Task<ServiceResult> AdjustAsync(
        Guid userId,
        int points,
        string reason,
        CancellationToken ct = default);

    Task<LoyaltyTierDto?> GetTierForUserAsync(Guid userId, CancellationToken ct = default);

    Task<int> GetEarlyAccessHoursAsync(Guid? userId, CancellationToken ct = default);

    Task<bool> HasFreeShippingAsync(Guid userId, CancellationToken ct = default);
}

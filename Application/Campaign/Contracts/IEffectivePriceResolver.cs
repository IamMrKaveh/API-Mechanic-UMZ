using Domain.Variant.ValueObjects;

namespace Application.Campaign.Contracts;

public sealed record EffectivePrice(
    VariantId VariantId,
    decimal NormalPrice,
    decimal UnitPrice,
    Guid? CampaignId,
    DateTime? CampaignEndsAt,
    int? CampaignRemainingQuota,
    bool CampaignAllowsDiscountCodes = true)
{
    public bool HasCampaign => CampaignId.HasValue;

    public decimal DiscountPercent => NormalPrice <= 0 || UnitPrice >= NormalPrice
        ? 0m
        : Math.Round((NormalPrice - UnitPrice) * 100m / NormalPrice, 0);

    public bool IsSoldOut => CampaignRemainingQuota.HasValue && CampaignRemainingQuota.Value <= 0;
}

public interface IEffectivePriceResolver
{
    Task<IReadOnlyDictionary<VariantId, EffectivePrice>> ResolveAsync(
        IReadOnlyCollection<VariantId> variantIds,
        Guid? userId,
        CancellationToken ct = default);
}

public interface ICampaignQuotaService
{
    Task<ServiceResult> ClaimAsync(
        IReadOnlyCollection<(Guid CampaignId, VariantId VariantId, int Quantity)> items,
        Guid orderId,
        Guid userId,
        CancellationToken ct = default);

    Task ReleaseForOrderAsync(Guid orderId, CancellationToken ct = default);
}

using Domain.Variant.ValueObjects;

namespace Domain.Campaign.ValueObjects;

public sealed record VariantCampaignContext(
    VariantId VariantId,
    Guid ProductId,
    Guid CategoryId,
    decimal SellingPrice);

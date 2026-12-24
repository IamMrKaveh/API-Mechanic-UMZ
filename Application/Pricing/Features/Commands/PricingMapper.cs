using Application.Pricing.Features.Shared;
using Domain.Pricing.Aggregates;

namespace Application.Pricing.Features.Commands;

public static class PricingMapper
{
    public static PriceSuggestionDto ToDto(
        PriceSuggestion suggestion,
        string sku = "",
        string productName = "") => new()
    {
        Id = suggestion.Id.Value,
        VariantId = suggestion.VariantId.Value,
        Sku = sku,
        ProductName = productName,
        CurrentPrice = suggestion.CurrentPrice,
        SuggestedPrice = suggestion.SuggestedPrice,
        ChangePercent = suggestion.CurrentPrice <= 0
            ? 0m
            : decimal.Round((suggestion.CurrentPrice - suggestion.SuggestedPrice) / suggestion.CurrentPrice * 100m, 2, MidpointRounding.AwayFromZero),
        Status = suggestion.Status.ToString(),
        Explanation = suggestion.Explanation,
        AverageDailySales = suggestion.AverageDailySales,
        StockCoverDays = suggestion.StockCoverDays,
        SalesWindowDays = suggestion.SalesWindowDays,
        UnitCost = suggestion.UnitCost,
        CampaignId = suggestion.CampaignId,
        RejectionReason = suggestion.RejectionReason,
        CreatedAt = suggestion.CreatedAt,
        DecidedAt = suggestion.DecidedAt
    };
}

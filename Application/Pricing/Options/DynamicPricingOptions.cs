namespace Application.Pricing.Options;

public sealed class DynamicPricingOptions
{
    public const string SectionName = "DynamicPricing";

    public int SalesWindowDays { get; set; } = 30;

    public decimal TargetStockCoverDays { get; set; } = 30m;

    public decimal StepPercentage { get; set; } = 5m;

    public decimal MaxChangePercentage { get; set; } = 15m;

    public decimal MinMarginPercentage { get; set; } = 30m;

    public int CooldownDays { get; set; } = 7;

    public int CampaignDurationDays { get; set; } = 14;

    public int SuggestionLimit { get; set; } = 200;
}

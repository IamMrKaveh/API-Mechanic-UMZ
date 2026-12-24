namespace Application.Loyalty.Options;

public sealed class LoyaltyOptions
{
    public const string SectionName = "Loyalty";

    public decimal PointValue { get; set; } = 1_000m;

    public int ReturnWindowDays { get; set; } = 14;

    public decimal MaxRedemptionPercentage { get; set; } = 20m;

    public int PointsExpiryDays { get; set; } = 365;

    public int TierWindowMonths { get; set; } = 12;
}

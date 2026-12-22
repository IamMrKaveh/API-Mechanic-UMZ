using System.ComponentModel.DataAnnotations;

namespace Application.Cart.Options;

public sealed class CartRecoveryOptions
{
    public const string SectionName = "AbandonedCartRecovery";

    [Range(1, 1440)]
    public int NotificationDelayMinutes { get; init; } = 60;

    [Range(1, 10080)]
    public int SmsDelayMinutes { get; init; } = 1440;

    [Range(1, 20160)]
    public int DiscountDelayMinutes { get; init; } = 2880;

    [Range(1, 90)]
    public int WeeklyCapDays { get; init; } = 7;

    [Range(1, 100)]
    public decimal DiscountPercent { get; init; } = 10m;

    [Range(1, 1000000000)]
    public decimal MaximumDiscountAmount { get; init; } = 200000m;

    [Range(1, 168)]
    public int DiscountValidityHours { get; init; } = 48;

    [Range(1, 100)]
    public int BatchSize { get; init; } = 100;

    [Range(1, 1440)]
    public int CheckIntervalMinutes { get; init; } = 5;
}

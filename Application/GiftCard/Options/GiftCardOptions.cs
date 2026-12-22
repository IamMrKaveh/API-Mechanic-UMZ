using System.ComponentModel.DataAnnotations;

namespace Application.GiftCard.Options;

public sealed class GiftCardOptions
{
    public const string SectionName = "GiftCard";

    [Range(1, 3650)]
    public int ValidityDays { get; init; } = 365;

    [Range(1, 100)]
    public int RedeemRateLimitAttempts { get; init; } = 5;

    [Range(1, 1440)]
    public int RedeemRateLimitWindowMinutes { get; init; } = 10;

    [Range(1, 1000)]
    public int ExpireBatchSize { get; init; } = 200;

    public string HmacKey { get; init; } = string.Empty;
}

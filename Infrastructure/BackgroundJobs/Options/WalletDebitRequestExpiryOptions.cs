namespace Infrastructure.BackgroundJobs.Options;

public sealed class WalletDebitRequestExpiryOptions
{
    public const string SectionName = "WalletDebitRequestExpiry";

    [Range(1, 1440)]
    public int CheckIntervalMinutes { get; init; } = 5;

    [Range(1, 60)]
    public int LockExpiryMinutes { get; init; } = 10;

    [Range(1, 500)]
    public int BatchSize { get; init; } = 50;
}

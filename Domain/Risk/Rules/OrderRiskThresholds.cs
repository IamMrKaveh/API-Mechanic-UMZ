namespace Domain.Risk.Rules;

public sealed record OrderRiskThresholds
{
    public int NewAccountDays { get; init; } = 7;
    public decimal NewAccountAmountThreshold { get; init; } = 5_000_000m;
    public int VelocityWindowHours { get; init; } = 24;
    public int VelocityOrderThreshold { get; init; } = 3;
    public int VelocityHighOrderThreshold { get; init; } = 5;
    public int PaymentFailureWindowDays { get; init; } = 30;
    public int PaymentFailureThreshold { get; init; } = 2;
    public int SharedIpWindowHours { get; init; } = 24;
    public int SharedIpUserThreshold { get; init; } = 2;
    public decimal UnusualAmountMultiplier { get; init; } = 5m;
    public decimal UnusualAmountMinimumAverage { get; init; } = 500_000m;
}

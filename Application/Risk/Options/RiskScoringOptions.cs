using Domain.Risk.Rules;

namespace Application.Risk.Options;

public sealed class RiskScoringOptions
{
    public const string SectionName = "RiskScoring";

    public int HoldThreshold { get; set; } = 70;

    public int MinimumLabelledOutcomes { get; set; } = 50;

    public int RetentionDays { get; set; } = 180;

    public int MaxScoringAttempts { get; set; } = 5;

    public int RetryBatchSize { get; set; } = 50;

    public int PurgeBatchSize { get; set; } = 200;

    public int QueueListLimit { get; set; } = 200;

    public int ModelTrainingLimit { get; set; } = 5_000;

    public int NewAccountDays { get; set; } = 7;

    public decimal NewAccountAmountThreshold { get; set; } = 5_000_000m;

    public int VelocityWindowHours { get; set; } = 24;

    public int VelocityOrderThreshold { get; set; } = 3;

    public int VelocityHighOrderThreshold { get; set; } = 5;

    public int PaymentFailureWindowDays { get; set; } = 30;

    public int PaymentFailureThreshold { get; set; } = 2;

    public int SharedIpWindowHours { get; set; } = 24;

    public int SharedIpUserThreshold { get; set; } = 2;

    public decimal UnusualAmountMultiplier { get; set; } = 5m;

    public decimal UnusualAmountMinimumAverage { get; set; } = 500_000m;

    public OrderRiskThresholds ToThresholds() => new()
    {
        NewAccountDays = NewAccountDays,
        NewAccountAmountThreshold = NewAccountAmountThreshold,
        VelocityWindowHours = VelocityWindowHours,
        VelocityOrderThreshold = VelocityOrderThreshold,
        VelocityHighOrderThreshold = VelocityHighOrderThreshold,
        PaymentFailureWindowDays = PaymentFailureWindowDays,
        PaymentFailureThreshold = PaymentFailureThreshold,
        SharedIpWindowHours = SharedIpWindowHours,
        SharedIpUserThreshold = SharedIpUserThreshold,
        UnusualAmountMultiplier = UnusualAmountMultiplier,
        UnusualAmountMinimumAverage = UnusualAmountMinimumAverage
    };
}

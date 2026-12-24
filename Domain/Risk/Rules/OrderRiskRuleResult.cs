namespace Domain.Risk.Rules;

public sealed record OrderRiskRuleResult
{
    public bool IsTriggered { get; init; }
    public string RuleName { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public int Points { get; init; }
    public string Description { get; init; } = string.Empty;

    public static OrderRiskRuleResult NotTriggered(string ruleName)
        => new() { IsTriggered = false, RuleName = ruleName };

    public static OrderRiskRuleResult Triggered(
        string ruleName,
        string label,
        int points,
        string description)
        => new()
        {
            IsTriggered = true,
            RuleName = ruleName,
            Label = label,
            Points = points,
            Description = description
        };
}

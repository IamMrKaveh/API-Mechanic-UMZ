namespace Domain.Risk.Rules;

public sealed class MissingUserAgentRule : IOrderRiskRule
{
    public const string Name = "MissingUserAgent";
    public const int Points = 5;
    private const string Label = "نبود شناسه مرورگر";

    public string RuleName => Name;

    public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
    {
        if (!context.HasUserAgent)
        {
            const string description = "اطلاعات مرورگر در زمان ثبت سفارش ثبت نشده است.";
            return Task.FromResult(OrderRiskRuleResult.Triggered(Name, Label, Points, description));
        }

        return Task.FromResult(OrderRiskRuleResult.NotTriggered(Name));
    }
}

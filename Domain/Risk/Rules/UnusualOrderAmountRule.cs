namespace Domain.Risk.Rules;

public sealed class UnusualOrderAmountRule : IOrderRiskRule
{
    public const string Name = "UnusualOrderAmount";
    public const int Points = 20;
    private const string Label = "مبلغ غیرعادی سفارش";

    public string RuleName => Name;

    public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
    {
        var thresholds = context.Thresholds;
        var average = context.PreviousOrdersAverageAmount;

        if (average is null || average < thresholds.UnusualAmountMinimumAverage)
            return Task.FromResult(OrderRiskRuleResult.NotTriggered(Name));

        var limit = average.Value * thresholds.UnusualAmountMultiplier;
        if (context.OrderAmount >= limit)
        {
            var description =
                $"مبلغ سفارش ({context.OrderAmount:N0}) بیش از {thresholds.UnusualAmountMultiplier} برابر میانگین سفارش‌های قبلی ({average.Value:N0}) است.";
            return Task.FromResult(OrderRiskRuleResult.Triggered(Name, Label, Points, description));
        }

        return Task.FromResult(OrderRiskRuleResult.NotTriggered(Name));
    }
}

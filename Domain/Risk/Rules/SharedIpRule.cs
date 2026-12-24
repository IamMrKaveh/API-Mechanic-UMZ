namespace Domain.Risk.Rules;

public sealed class SharedIpRule : IOrderRiskRule
{
    public const string Name = "SharedIpVelocity";
    public const int Points = 25;
    private const string Label = "سفارش‌های متعدد از یک IP";

    public string RuleName => Name;

    public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
    {
        var thresholds = context.Thresholds;

        if (context.SameIpDistinctUsersInWindow >= thresholds.SharedIpUserThreshold)
        {
            var description =
                $"{context.SameIpOrdersInWindow} سفارش از {context.SameIpDistinctUsersInWindow} کاربر متفاوت با یک IP در {thresholds.SharedIpWindowHours} ساعت اخیر ثبت شده است.";
            return Task.FromResult(OrderRiskRuleResult.Triggered(Name, Label, Points, description));
        }

        return Task.FromResult(OrderRiskRuleResult.NotTriggered(Name));
    }
}

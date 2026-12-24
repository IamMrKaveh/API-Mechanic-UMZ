namespace Domain.Risk.Rules;

public sealed class OrderVelocityRule : IOrderRiskRule
{
    public const string Name = "OrderVelocity";
    public const int StandardPoints = 20;
    public const int HighPoints = 30;
    private const string Label = "سرعت بالای ثبت سفارش";

    public string RuleName => Name;

    public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
    {
        var thresholds = context.Thresholds;

        if (context.OrdersInVelocityWindow >= thresholds.VelocityHighOrderThreshold)
        {
            var description =
                $"{context.OrdersInVelocityWindow} سفارش در {thresholds.VelocityWindowHours} ساعت اخیر ثبت شده است (آستانه هشدار: {thresholds.VelocityHighOrderThreshold}).";
            return Task.FromResult(OrderRiskRuleResult.Triggered(Name, Label, HighPoints, description));
        }

        if (context.OrdersInVelocityWindow >= thresholds.VelocityOrderThreshold)
        {
            var description =
                $"{context.OrdersInVelocityWindow} سفارش در {thresholds.VelocityWindowHours} ساعت اخیر ثبت شده است (آستانه: {thresholds.VelocityOrderThreshold}).";
            return Task.FromResult(OrderRiskRuleResult.Triggered(Name, Label, StandardPoints, description));
        }

        return Task.FromResult(OrderRiskRuleResult.NotTriggered(Name));
    }
}

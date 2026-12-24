namespace Domain.Risk.Rules;

public sealed class PaymentFailureRule : IOrderRiskRule
{
    public const string Name = "PaymentFailureHistory";
    public const int Points = 15;
    private const string Label = "سابقه پرداخت‌های ناموفق";

    public string RuleName => Name;

    public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
    {
        var thresholds = context.Thresholds;

        if (context.FailedPaymentCount >= thresholds.PaymentFailureThreshold)
        {
            var description =
                $"{context.FailedPaymentCount} پرداخت ناموفق در {thresholds.PaymentFailureWindowDays} روز اخیر ثبت شده است (آستانه: {thresholds.PaymentFailureThreshold}).";
            return Task.FromResult(OrderRiskRuleResult.Triggered(Name, Label, Points, description));
        }

        return Task.FromResult(OrderRiskRuleResult.NotTriggered(Name));
    }
}

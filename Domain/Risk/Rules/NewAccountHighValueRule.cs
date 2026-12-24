namespace Domain.Risk.Rules;

public sealed class NewAccountHighValueRule : IOrderRiskRule
{
    public const string Name = "NewAccountHighValue";
    public const int Points = 25;
    private const string Label = "حساب جدید با سفارش پرارزش";

    public string RuleName => Name;

    public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
    {
        var thresholds = context.Thresholds;

        if (context.AccountCreatedAt.HasValue &&
            context.AccountAgeDays < thresholds.NewAccountDays &&
            context.OrderAmount >= thresholds.NewAccountAmountThreshold)
        {
            var description =
                $"عمر حساب {context.AccountAgeDays} روز است و مبلغ سفارش ({context.OrderAmount:N0}) از آستانه {thresholds.NewAccountAmountThreshold:N0} بیشتر است.";
            return Task.FromResult(OrderRiskRuleResult.Triggered(Name, Label, Points, description));
        }

        return Task.FromResult(OrderRiskRuleResult.NotTriggered(Name));
    }
}

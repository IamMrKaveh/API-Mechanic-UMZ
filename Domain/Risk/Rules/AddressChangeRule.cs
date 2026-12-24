namespace Domain.Risk.Rules;

public sealed class AddressChangeRule : IOrderRiskRule
{
    public const string Name = "AddressChanged";
    public const int Points = 10;
    private const string Label = "تغییر آدرس تحویل";

    public string RuleName => Name;

    public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
    {
        if (context.PriorOrderCount > 0 && context.AddressChanged)
        {
            const string description = "آدرس تحویل این سفارش با آدرس آخرین سفارش قبلی کاربر متفاوت است.";
            return Task.FromResult(OrderRiskRuleResult.Triggered(Name, Label, Points, description));
        }

        return Task.FromResult(OrderRiskRuleResult.NotTriggered(Name));
    }
}

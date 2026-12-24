namespace Domain.Risk.Rules;

public interface IOrderRiskRule
{
    string RuleName { get; }

    Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default);
}

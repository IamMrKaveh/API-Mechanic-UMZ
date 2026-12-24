using Domain.Risk.Entities;
using Domain.Risk.Rules;

namespace Domain.Risk.Services;

public sealed record OrderRiskScore(int Score, IReadOnlyList<RiskFactor> Factors);

public static class OrderRiskScorer
{
    public const int MaxScore = 100;

    public static OrderRiskScore Score(IEnumerable<OrderRiskRuleResult> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var factors = new List<RiskFactor>();
        var total = 0;

        foreach (var result in results)
        {
            if (!result.IsTriggered)
                continue;

            factors.Add(RiskFactor.Create(result.RuleName, result.Label, result.Points, result.Description));
            total += result.Points;
        }

        return new OrderRiskScore(Math.Clamp(total, 0, MaxScore), factors);
    }
}

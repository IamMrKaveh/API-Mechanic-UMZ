using System.Globalization;
using Domain.Risk.Rules;

namespace Domain.Risk.Services;

public static class RiskFeatures
{
    public static readonly IReadOnlyList<string> FeatureNames =
    [
        "new_account",
        "order_velocity",
        "payment_failures",
        "address_changed",
        "shared_ip",
        "amount_ratio",
        "missing_user_agent",
        "rule_score"
    ];

    public static decimal[] Extract(OrderRiskContext context, int ruleScore)
    {
        ArgumentNullException.ThrowIfNull(context);

        var thresholds = context.Thresholds;
        var newAccount = context.AccountCreatedAt.HasValue &&
                         context.AccountAgeDays < thresholds.NewAccountDays
            ? 1m
            : 0m;
        var velocity = Math.Min(context.OrdersInVelocityWindow, 10) / 10m;
        var paymentFailures = Math.Min(context.FailedPaymentCount, 5) / 5m;
        var addressChanged = context.PriorOrderCount > 0 && context.AddressChanged ? 1m : 0m;
        var sharedIp = Math.Min(context.SameIpDistinctUsersInWindow, 5) / 5m;
        var amountRatio = context.PreviousOrdersAverageAmount is > 0m
            ? Math.Min(context.OrderAmount / context.PreviousOrdersAverageAmount.Value, 10m) / 10m
            : 0m;
        var missingUserAgent = context.HasUserAgent ? 0m : 1m;
        var normalizedRuleScore = Math.Clamp(ruleScore, 0, 100) / 100m;

        return
        [
            newAccount,
            velocity,
            paymentFailures,
            addressChanged,
            sharedIp,
            amountRatio,
            missingUserAgent,
            normalizedRuleScore
        ];
    }

    public static string Serialize(IReadOnlyList<decimal> features)
    {
        ArgumentNullException.ThrowIfNull(features);

        return string.Join(
            ',',
            features.Select(f => f.ToString("0.########", CultureInfo.InvariantCulture)));
    }

    public static decimal[] Deserialize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return new decimal[FeatureNames.Count];

        var parts = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var features = new decimal[FeatureNames.Count];

        for (var i = 0; i < features.Length && i < parts.Length; i++)
        {
            features[i] = decimal.TryParse(parts[i], NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : 0m;
        }

        return features;
    }
}

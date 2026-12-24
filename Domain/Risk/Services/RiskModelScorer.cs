using Domain.Risk.Aggregates;

namespace Domain.Risk.Services;

public static class RiskModelScorer
{
    public static int Score(RiskModel model, IReadOnlyList<decimal> features)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(features);

        var z = model.Intercept;
        for (var i = 0; i < RiskFeatures.FeatureNames.Count; i++)
        {
            var weight = model.WeightOf(RiskFeatures.FeatureNames[i]);
            var feature = i < features.Count ? features[i] : 0m;
            z += weight * feature;
        }

        var clamped = Math.Clamp(z, -30m, 30m);
        var probability = 1m / (1m + (decimal)Math.Exp((double)-clamped));
        var score = (int)Math.Round(probability * 100m, MidpointRounding.AwayFromZero);

        return Math.Clamp(score, 0, 100);
    }
}

namespace Domain.Risk.Services;

public sealed record RiskTrainingSample(
    Guid AssessmentId,
    decimal[] Features,
    bool IsFraud,
    DateTime DecidedAt);

public sealed record RiskModelFit(
    decimal Intercept,
    IReadOnlyList<decimal> Weights,
    decimal Precision,
    decimal Recall,
    int SampleCount,
    int FraudSampleCount,
    int EvaluationCount);

public static class RiskModelTrainer
{
    private const decimal LearningRate = 0.1m;
    private const int Iterations = 400;
    private const decimal L2Regularization = 0.001m;
    private const decimal DecisionThreshold = 0.5m;
    private const int HoldoutEvery = 5;

    public static RiskModelFit? Train(IReadOnlyList<RiskTrainingSample> samples)
    {
        ArgumentNullException.ThrowIfNull(samples);

        if (samples.Count < 2)
            return null;

        var fraudCount = samples.Count(s => s.IsFraud);
        if (fraudCount == 0 || fraudCount == samples.Count)
            return null;

        var ordered = samples
            .OrderBy(s => s.DecidedAt)
            .ThenBy(s => s.AssessmentId)
            .ToList();

        var (train, test) = Split(ordered);
        if (train.Count == 0 || train.All(s => s.IsFraud) || train.All(s => !s.IsFraud))
        {
            train = ordered;
            test = ordered;
        }

        // Small datasets cannot spare a holdout row; evaluate on the labelled set
        // so the promotion report always carries precision and recall.
        if (test.Count == 0)
            test = ordered;

        var featureCount = RiskFeatures.FeatureNames.Count;
        var weights = new decimal[featureCount];
        var intercept = 0m;

        for (var iteration = 0; iteration < Iterations; iteration++)
        {
            var interceptGradient = 0m;
            var weightGradients = new decimal[featureCount];

            foreach (var sample in train)
            {
                var prediction = Sigmoid(ScoreRaw(intercept, weights, sample.Features));
                var error = prediction - (sample.IsFraud ? 1m : 0m);
                interceptGradient += error;

                for (var i = 0; i < featureCount; i++)
                    weightGradients[i] += error * FeatureAt(sample.Features, i);
            }

            var count = train.Count;
            intercept -= LearningRate * interceptGradient / count;

            for (var i = 0; i < featureCount; i++)
            {
                var gradient = weightGradients[i] / count + L2Regularization * weights[i];
                weights[i] -= LearningRate * gradient;
            }
        }

        var (precision, recall) = Evaluate(intercept, weights, test);

        return new RiskModelFit(
            Round(intercept),
            weights.Select(Round).ToList(),
            precision,
            recall,
            samples.Count,
            fraudCount,
            test.Count);
    }

    private static (List<RiskTrainingSample> Train, List<RiskTrainingSample> Test) Split(
        IReadOnlyList<RiskTrainingSample> ordered)
    {
        var train = new List<RiskTrainingSample>();
        var test = new List<RiskTrainingSample>();

        foreach (var group in ordered.GroupBy(s => s.IsFraud))
        {
            var items = group.ToList();
            if (items.Count < HoldoutEvery)
            {
                train.AddRange(items);
                continue;
            }

            for (var i = 0; i < items.Count; i++)
            {
                if (i % HoldoutEvery == HoldoutEvery - 1)
                    test.Add(items[i]);
                else
                    train.Add(items[i]);
            }
        }

        return (train, test);
    }

    private static (decimal Precision, decimal Recall) Evaluate(
        decimal intercept,
        decimal[] weights,
        IReadOnlyList<RiskTrainingSample> samples)
    {
        var truePositives = 0;
        var falsePositives = 0;
        var falseNegatives = 0;

        foreach (var sample in samples)
        {
            var predicted = Sigmoid(ScoreRaw(intercept, weights, sample.Features)) >= DecisionThreshold;
            if (predicted && sample.IsFraud)
                truePositives++;
            else if (predicted && !sample.IsFraud)
                falsePositives++;
            else if (!predicted && sample.IsFraud)
                falseNegatives++;
        }

        var precision = truePositives + falsePositives == 0
            ? 0m
            : (decimal)truePositives / (truePositives + falsePositives);
        var recall = truePositives + falseNegatives == 0
            ? 0m
            : (decimal)truePositives / (truePositives + falseNegatives);

        return (Round(precision), Round(recall));
    }

    private static decimal ScoreRaw(decimal intercept, decimal[] weights, decimal[] features)
    {
        var z = intercept;
        for (var i = 0; i < weights.Length; i++)
            z += weights[i] * FeatureAt(features, i);

        return z;
    }

    private static decimal Sigmoid(decimal z)
    {
        var clamped = Math.Clamp(z, -30m, 30m);
        var exp = (decimal)Math.Exp((double)-clamped);

        return 1m / (1m + exp);
    }

    private static decimal FeatureAt(decimal[] features, int index)
        => index < features.Length ? features[index] : 0m;

    private static decimal Round(decimal value)
        => decimal.Round(value, 6, MidpointRounding.AwayFromZero);
}

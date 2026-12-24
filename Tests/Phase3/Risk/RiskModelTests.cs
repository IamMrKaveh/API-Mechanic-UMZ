using Domain.Risk.Aggregates;
using Domain.Risk.Entities;
using Domain.Risk.Rules;
using Domain.Risk.Services;
using SharedKernel.Exceptions;

namespace Tests.Phase3.Risk;

public class RiskModelTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

    private static RiskModel Model(
        int version = 1,
        decimal intercept = 0m,
        decimal ruleScoreWeight = 0m,
        decimal precision = 0.8m,
        decimal recall = 0.75m,
        int sampleCount = 10,
        int fraudSampleCount = 3)
    {
        var coefficients = RiskFeatures.FeatureNames
            .Select(name => RiskModelCoefficient.Create(
                name,
                name == "rule_score" ? ruleScoreWeight : 0m))
            .ToList();

        return RiskModel.Create(
            version,
            intercept,
            coefficients,
            precision,
            recall,
            sampleCount,
            fraudSampleCount,
            Now);
    }

    private static RiskTrainingSample Sample(Guid id, bool fraud, DateTime decidedAt, decimal ruleScore)
    {
        var features = new decimal[RiskFeatures.FeatureNames.Count];
        features[0] = fraud ? 1m : 0m;
        features[1] = fraud ? 0.8m : 0.1m;
        features[2] = fraud ? 0.6m : 0m;
        features[3] = fraud ? 1m : 0m;
        features[4] = fraud ? 0.8m : 0m;
        features[5] = fraud ? 0.9m : 0.1m;
        features[6] = fraud ? 1m : 0m;
        features[7] = ruleScore;

        return new RiskTrainingSample(id, features, fraud, decidedAt);
    }

    private static List<RiskTrainingSample> SeparableSamples(int fraud = 10, int legitimate = 30)
    {
        var samples = new List<RiskTrainingSample>();
        for (var i = 0; i < fraud; i++)
            samples.Add(Sample(Guid.NewGuid(), true, Now.AddMinutes(i), 0.85m + (i * 0.01m)));

        for (var i = 0; i < legitimate; i++)
            samples.Add(Sample(Guid.NewGuid(), false, Now.AddMinutes(100 + i), 0.1m + (i * 0.005m)));

        return samples;
    }

    [Fact]
    public void RiskFeatures_Extract_NormalizesTheContext()
    {
        var context = new OrderRiskContext
        {
            OrderAmount = 4_000_000m,
            OrderCreatedAt = Now,
            AccountCreatedAt = Now.AddDays(-2),
            PriorOrderCount = 2,
            OrdersInVelocityWindow = 4,
            FailedPaymentCount = 3,
            AddressChanged = true,
            SameIpDistinctUsersInWindow = 2,
            HasUserAgent = false,
            PreviousOrdersAverageAmount = 1_000_000m,
            Thresholds = new OrderRiskThresholds()
        };

        var features = RiskFeatures.Extract(context, 65);

        features.Length.ShouldBe(RiskFeatures.FeatureNames.Count);
        features[0].ShouldBe(1m);
        features[1].ShouldBe(0.4m);
        features[2].ShouldBe(0.6m);
        features[3].ShouldBe(1m);
        features[4].ShouldBe(0.4m);
        features[5].ShouldBe(0.4m);
        features[6].ShouldBe(1m);
        features[7].ShouldBe(0.65m);
    }

    [Fact]
    public void RiskFeatures_Extract_DoesNotFlagAddressChangeForAFirstOrder()
    {
        var context = new OrderRiskContext
        {
            OrderAmount = 1_000_000m,
            OrderCreatedAt = Now,
            AccountCreatedAt = Now.AddDays(-30),
            PriorOrderCount = 0,
            AddressChanged = true,
            HasUserAgent = true
        };

        var features = RiskFeatures.Extract(context, 0);

        features[0].ShouldBe(0m);
        features[3].ShouldBe(0m);
        features[5].ShouldBe(0m);
        features[6].ShouldBe(0m);
        features[7].ShouldBe(0m);
    }

    [Fact]
    public void RiskFeatures_SerializeAndDeserialize_RoundTripInvariantly()
    {
        var features = new[] { 1m, 0.4m, 0.6m, 0m, 0.5m, 0.12345678m, 1m, 0.65m };

        var serialized = RiskFeatures.Serialize(features);
        var parsed = RiskFeatures.Deserialize(serialized);

        serialized.ShouldBe("1,0.4,0.6,0,0.5,0.12345678,1,0.65");
        parsed.ShouldBe(features);
    }

    [Fact]
    public void RiskFeatures_Deserialize_HandlesEmptyAndMalformedValues()
    {
        RiskFeatures.Deserialize("").ShouldBe(new decimal[RiskFeatures.FeatureNames.Count]);
        RiskFeatures.Deserialize("   ").ShouldBe(new decimal[RiskFeatures.FeatureNames.Count]);

        var malformed = RiskFeatures.Deserialize("abc,0.5");

        malformed.Length.ShouldBe(RiskFeatures.FeatureNames.Count);
        malformed[0].ShouldBe(0m);
        malformed[1].ShouldBe(0.5m);
        malformed[7].ShouldBe(0m);
    }

    [Fact]
    public void Trainer_ReturnsNullWhenThereIsNothingToLearnFrom()
    {
        RiskModelTrainer.Train([]).ShouldBeNull();
        RiskModelTrainer.Train([Sample(Guid.NewGuid(), true, Now, 0.9m)]).ShouldBeNull();
        RiskModelTrainer.Train([.. SeparableSamples().Where(s => !s.IsFraud)]).ShouldBeNull();
        RiskModelTrainer.Train([.. SeparableSamples().Where(s => s.IsFraud)]).ShouldBeNull();
    }

    [Fact]
    public void Trainer_LearnsToSeparateLabelledOutcomes()
    {
        var fit = RiskModelTrainer.Train(SeparableSamples());

        fit.ShouldNotBeNull();
        fit!.Weights.Count.ShouldBe(RiskFeatures.FeatureNames.Count);
        fit.SampleCount.ShouldBe(40);
        fit.FraudSampleCount.ShouldBe(10);
        fit.EvaluationCount.ShouldBeGreaterThan(0);
        fit.Precision.ShouldBeInRange(0m, 1m);
        fit.Recall.ShouldBeInRange(0m, 1m);
        fit.Precision.ShouldBeGreaterThanOrEqualTo(0.75m);
        fit.Recall.ShouldBeGreaterThanOrEqualTo(0.75m);
    }

    [Fact]
    public void Trainer_IsDeterministic()
    {
        var samples = SeparableSamples();

        var first = RiskModelTrainer.Train(samples);
        var second = RiskModelTrainer.Train(samples);

        first.ShouldNotBeNull();
        second.ShouldNotBeNull();
        first!.Intercept.ShouldBe(second!.Intercept);
        first.Weights.ShouldBe(second.Weights);
        first.Precision.ShouldBe(second.Precision);
        first.Recall.ShouldBe(second.Recall);
    }

    [Fact]
    public void Trainer_WorksWithASmallImbalancedDataset()
    {
        var samples = new List<RiskTrainingSample>
        {
            Sample(Guid.NewGuid(), true, Now, 0.9m),
            Sample(Guid.NewGuid(), true, Now.AddMinutes(1), 0.85m),
            Sample(Guid.NewGuid(), false, Now.AddMinutes(2), 0.1m),
            Sample(Guid.NewGuid(), false, Now.AddMinutes(3), 0.15m)
        };

        var fit = RiskModelTrainer.Train(samples);

        fit.ShouldNotBeNull();
        fit!.SampleCount.ShouldBe(4);
        fit.FraudSampleCount.ShouldBe(2);
        fit.EvaluationCount.ShouldBe(4);
    }

    [Fact]
    public void ModelScorer_ReturnsFiftyForANeutralModelAndClampsToTheRange()
    {
        var neutral = Model();
        var features = new decimal[RiskFeatures.FeatureNames.Count];

        RiskModelScorer.Score(neutral, features).ShouldBe(50);

        var strong = Model(intercept: 0m, ruleScoreWeight: 20m);
        var highFeatures = new decimal[RiskFeatures.FeatureNames.Count];
        highFeatures[7] = 1m;
        RiskModelScorer.Score(strong, highFeatures).ShouldBe(100);

        var negative = Model(intercept: 0m, ruleScoreWeight: -20m);
        RiskModelScorer.Score(negative, highFeatures).ShouldBe(0);
    }

    [Fact]
    public void ModelScorer_IsMonotonicInWeightedFeatures()
    {
        var model = Model(intercept: -2m, ruleScoreWeight: 6m);
        var low = new decimal[RiskFeatures.FeatureNames.Count];
        low[7] = 0.1m;
        var high = new decimal[RiskFeatures.FeatureNames.Count];
        high[7] = 0.9m;

        RiskModelScorer.Score(model, high).ShouldBeGreaterThan(RiskModelScorer.Score(model, low));
    }

    [Fact]
    public void Model_ValidatesItsInputs()
    {
        var coefficients = new[] { RiskModelCoefficient.Create("rule_score", 1m) };

        Should.Throw<DomainException>(() => RiskModel.Create(0, 0m, coefficients, 0.5m, 0.5m, 5, 1, Now));
        Should.Throw<DomainException>(() => RiskModel.Create(1, 0m, [], 0.5m, 0.5m, 5, 1, Now));
        Should.Throw<DomainException>(() => RiskModel.Create(1, 0m, coefficients, 1.5m, 0.5m, 5, 1, Now));
        Should.Throw<DomainException>(() => RiskModel.Create(1, 0m, coefficients, 0.5m, -0.1m, 5, 1, Now));
        Should.Throw<DomainException>(() => RiskModel.Create(1, 0m, coefficients, 0.5m, 0.5m, 0, 0, Now));
        Should.Throw<DomainException>(() => RiskModel.Create(1, 0m, coefficients, 0.5m, 0.5m, 5, 6, Now));
        Should.Throw<DomainException>(() => RiskModelCoefficient.Create(" ", 1m));
    }

    [Fact]
    public void Model_PromoteAndDemote_ToggleTheOperativeFlag()
    {
        var model = Model(version: 2);

        model.Label.ShouldBe("model-v2");
        model.IsOperative.ShouldBeFalse();
        model.WeightOf("rule_score").ShouldBe(0m);
        model.WeightOf("unknown").ShouldBe(0m);

        model.Promote(Now);

        model.IsOperative.ShouldBeTrue();
        model.PromotedAt.ShouldBe(Now);

        var promotedAt = model.PromotedAt;
        model.Promote(Now.AddHours(1));
        model.PromotedAt.ShouldBe(promotedAt);

        model.Demote();

        model.IsOperative.ShouldBeFalse();
        model.PromotedAt.ShouldBeNull();

        model.Demote();
        model.IsOperative.ShouldBeFalse();
    }
}

using Application.Experiment.Services;

namespace Tests.Application.Experiment;

public class ExperimentStatisticsTests
{
    [Fact]
    public void ConversionRate_IsZeroWithoutExposures()
    {
        ExperimentStatistics.ConversionRate(0, 0).ShouldBe(0m);
        ExperimentStatistics.ConversionRate(5, 100).ShouldBe(0.05m);
    }

    [Fact]
    public void SampleRatioMismatch_FlagsLargeDeviationOnly()
    {
        var balanced = new List<(int Weight, int Exposures)> { (50, 500), (50, 500) };
        var skewed = new List<(int Weight, int Exposures)> { (50, 800), (50, 200) };

        ExperimentStatistics.HasSampleRatioMismatch(balanced).ShouldBeFalse();
        ExperimentStatistics.HasSampleRatioMismatch(skewed).ShouldBeTrue();
    }

    [Fact]
    public void MinimumSampleWarning_FlagsSmallVariants()
    {
        ExperimentStatistics.HasMinimumSampleWarning([500, 50], 100).ShouldBeTrue();
        ExperimentStatistics.HasMinimumSampleWarning([500, 500], 100).ShouldBeFalse();
    }

    [Fact]
    public void TwoProportionZTest_DetectsASignificantDifference()
    {
        var (_, pValue, lower, upper, isSignificant) = ExperimentStatistics.TwoProportionZTest(
            controlConversions: 50,
            controlExposures: 1000,
            treatmentConversions: 120,
            treatmentExposures: 1000);

        isSignificant.ShouldBeTrue();
        pValue.ShouldBeLessThan(0.05m);
        lower.ShouldBeGreaterThan(0m);
        upper.ShouldBeGreaterThan(lower);
    }

    [Fact]
    public void TwoProportionZTest_ReturnsNeutralResultForIdenticalRates()
    {
        var (zScore, pValue, _, _, isSignificant) = ExperimentStatistics.TwoProportionZTest(
            controlConversions: 100,
            controlExposures: 1000,
            treatmentConversions: 100,
            treatmentExposures: 1000);

        zScore.ShouldBe(0m);
        pValue.ShouldBe(1m);
        isSignificant.ShouldBeFalse();
    }

    [Fact]
    public void TwoProportionZTest_HandlesEmptySamples()
    {
        var (zScore, pValue, _, _, isSignificant) = ExperimentStatistics.TwoProportionZTest(0, 0, 0, 0);

        zScore.ShouldBe(0m);
        pValue.ShouldBe(1m);
        isSignificant.ShouldBeFalse();
    }
}

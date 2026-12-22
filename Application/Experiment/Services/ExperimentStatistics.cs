namespace Application.Experiment.Services;

public static class ExperimentStatistics
{
    private const decimal Z95 = 1.959963984540054m;

    public static decimal ConversionRate(int conversions, int exposures)
        => exposures <= 0 ? 0m : Math.Round((decimal)conversions / exposures, 6);

    public static decimal ExpectedShare(int weight) => weight / 100m;

    public static decimal ObservedShare(int exposures, int totalExposures)
        => totalExposures <= 0 ? 0m : Math.Round((decimal)exposures / totalExposures, 6);

    public static bool HasSampleRatioMismatch(
        IReadOnlyCollection<(int Weight, int Exposures)> variants,
        decimal tolerance = 0.05m)
    {
        var total = variants.Sum(v => v.Exposures);
        if (total <= 0) return false;

        return variants.Any(variant =>
        {
            var expected = variant.Weight / 100m;
            var observed = (decimal)variant.Exposures / total;
            return Math.Abs(observed - expected) > tolerance;
        });
    }

    public static bool HasMinimumSampleWarning(
        IReadOnlyCollection<int> exposuresPerVariant,
        int minimumSamplePerVariant)
        => exposuresPerVariant.Any(exposures => exposures < minimumSamplePerVariant);

    public static (decimal ZScore, decimal PValue, decimal Lower, decimal Upper, bool IsSignificant) TwoProportionZTest(
        int controlConversions,
        int controlExposures,
        int treatmentConversions,
        int treatmentExposures)
    {
        if (controlExposures <= 0 || treatmentExposures <= 0)
            return (0m, 1m, 0m, 0m, false);

        var controlRate = (decimal)controlConversions / controlExposures;
        var treatmentRate = (decimal)treatmentConversions / treatmentExposures;
        var pooled = (decimal)(controlConversions + treatmentConversions)
            / (controlExposures + treatmentExposures);

        if (pooled is <= 0m or >= 1m)
            return (0m, 1m, 0m, 0m, false);

        var standardError = (double)Math.Sqrt(
            (double)pooled * (double)(1m - pooled) * (1.0 / controlExposures + 1.0 / treatmentExposures));

        if (standardError <= 0)
            return (0m, 1m, 0m, 0m, false);

        var difference = (double)(treatmentRate - controlRate);
        var z = difference / standardError;
        var pValue = 2m * (1m - (decimal)NormalCumulative(Math.Abs(z)));

        var unpooledError = (double)Math.Sqrt(
            (double)controlRate * (double)(1m - controlRate) / controlExposures
            + (double)treatmentRate * (double)(1m - treatmentRate) / treatmentExposures);

        var margin = (decimal)Z95 * (decimal)unpooledError;
        var lower = treatmentRate - controlRate - margin;
        var upper = treatmentRate - controlRate + margin;

        return (
            Math.Round((decimal)z, 6),
            Math.Round(pValue, 6),
            Math.Round(lower, 6),
            Math.Round(upper, 6),
            pValue < 0.05m);
    }

    private static double NormalCumulative(double value)
    {
        const double inverseSqrtTwo = 0.7071067811865475;
        return 0.5 * (1.0 + Erf(value * inverseSqrtTwo));
    }

    private static double Erf(double value)
    {
        const double a1 = 0.254829592;
        const double a2 = -0.284496736;
        const double a3 = 1.421413741;
        const double a4 = -1.453152027;
        const double a5 = 1.061405429;
        const double p = 0.3275911;

        var sign = value < 0 ? -1.0 : 1.0;
        var absolute = Math.Abs(value);
        var t = 1.0 / (1.0 + p * absolute);
        var y = 1.0 - (((((a5 * t + a4) * t) + a3) * t + a2) * t + a1) * t * Math.Exp(-absolute * absolute);

        return sign * y;
    }
}

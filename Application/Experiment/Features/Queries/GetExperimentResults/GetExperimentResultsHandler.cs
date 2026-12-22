using Application.Experiment.Features.Shared;
using Application.Experiment.Services;
using Domain.Experiment.Interfaces;
using Domain.Experiment.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Experiment.Features.Queries.GetExperimentResults;

public sealed record GetExperimentResultsQuery(Guid Id) : IQuery<ExperimentResultsDto>;

public sealed class GetExperimentResultsHandler(
    IExperimentRepository experimentRepository,
    IFeatureManager featureManager)
    : IQueryHandler<GetExperimentResultsQuery, ExperimentResultsDto>
{
    private const int MinimumSamplePerVariant = 100;

    public async Task<ServiceResult<ExperimentResultsDto>> Handle(
        GetExperimentResultsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return ServiceResult<ExperimentResultsDto>.Failure("قابلیت آزمایش A/B غیرفعال است.");

        var experiment = await experimentRepository.GetByIdAsync(ExperimentId.From(request.Id), ct);
        if (experiment is null)
            return ServiceResult<ExperimentResultsDto>.NotFound("آزمایش یافت نشد.");

        var exposures = await experimentRepository.ListExposuresAsync(experiment.Id, ct);
        var conversions = await experimentRepository.ListConversionsAsync(experiment.Id, ct);

        var exposuresByVariant = experiment.Variants.ToDictionary(
            v => v.Key,
            v => exposures.Count(e => string.Equals(e.VariantKey, v.Key, StringComparison.Ordinal)),
            StringComparer.Ordinal);

        var conversionsByVariant = experiment.Variants.ToDictionary(
            v => v.Key,
            v => conversions
                .Where(c => string.Equals(c.VariantKey, v.Key, StringComparison.Ordinal))
                .ToList(),
            StringComparer.Ordinal);

        var totalExposures = exposuresByVariant.Values.Sum();
        var totalConversions = conversionsByVariant.Values.Sum(c => c.Count);

        var variantResults = experiment.Variants
            .Select(variant =>
            {
                var variantExposures = exposuresByVariant[variant.Key];
                var variantConversions = conversionsByVariant[variant.Key];
                var revenue = variantConversions.Sum(c => c.Revenue);

                return new ExperimentVariantResultDto
                {
                    VariantKey = variant.Key,
                    Weight = variant.Weight,
                    Exposures = variantExposures,
                    Conversions = variantConversions.Count,
                    ConversionRate = ExperimentStatistics.ConversionRate(variantConversions.Count, variantExposures),
                    TotalRevenue = revenue,
                    RevenuePerSubject = variantExposures <= 0
                        ? 0m
                        : Math.Round(revenue / variantExposures, 2),
                    ExpectedShare = ExperimentStatistics.ExpectedShare(variant.Weight),
                    ObservedShare = ExperimentStatistics.ObservedShare(variantExposures, totalExposures)
                };
            })
            .ToList();

        var comparisons = new List<ExperimentVariantComparisonDto>();
        if (experiment.Variants.Count >= 2)
        {
            var control = experiment.Variants[0];
            var controlExposures = exposuresByVariant[control.Key];
            var controlConversions = conversionsByVariant[control.Key].Count;

            foreach (var treatment in experiment.Variants.Skip(1))
            {
                var treatmentExposures = exposuresByVariant[treatment.Key];
                var treatmentConversions = conversionsByVariant[treatment.Key].Count;
                var (zScore, pValue, lower, upper, isSignificant) = ExperimentStatistics.TwoProportionZTest(
                    controlConversions,
                    controlExposures,
                    treatmentConversions,
                    treatmentExposures);

                comparisons.Add(new ExperimentVariantComparisonDto
                {
                    ControlVariantKey = control.Key,
                    TreatmentVariantKey = treatment.Key,
                    ZScore = zScore,
                    PValue = pValue,
                    ConfidenceIntervalLower = lower,
                    ConfidenceIntervalUpper = upper,
                    IsSignificant = isSignificant
                });
            }
        }

        var results = new ExperimentResultsDto
        {
            ExperimentId = experiment.Id.Value,
            Key = experiment.Key.Value,
            Status = experiment.Status.ToString(),
            PrimaryMetric = experiment.PrimaryMetric,
            TotalExposures = totalExposures,
            TotalConversions = totalConversions,
            OverallConversionRate = ExperimentStatistics.ConversionRate(totalConversions, totalExposures),
            SampleRatioMismatchWarning = ExperimentStatistics.HasSampleRatioMismatch(
                experiment.Variants.Select(v => (v.Weight, exposuresByVariant[v.Key])).ToList()),
            MinimumSampleWarning = ExperimentStatistics.HasMinimumSampleWarning(
                exposuresByVariant.Values.ToList(),
                MinimumSamplePerVariant),
            MinimumSamplePerVariant = MinimumSamplePerVariant,
            Variants = variantResults,
            Comparisons = comparisons
        };

        return ServiceResult<ExperimentResultsDto>.Success(results);
    }
}

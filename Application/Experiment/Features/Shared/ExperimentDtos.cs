namespace Application.Experiment.Features.Shared;

public sealed record ExperimentVariantDto
{
    public string Key { get; init; } = string.Empty;
    public int Weight { get; init; }
}

public sealed record ExperimentDto
{
    public Guid Id { get; init; }
    public string Key { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string Status { get; init; } = string.Empty;
    public int TrafficAllocation { get; init; }
    public string PrimaryMetric { get; init; } = string.Empty;
    public DateTime? StartAt { get; init; }
    public DateTime? EndAt { get; init; }
    public DateTime CreatedAt { get; init; }
    public IReadOnlyList<ExperimentVariantDto> Variants { get; init; } = [];
}

public sealed record ExperimentAssignmentDto
{
    public string ExperimentKey { get; init; } = string.Empty;
    public string VariantKey { get; init; } = string.Empty;
}

public sealed record ExperimentVariantResultDto
{
    public string VariantKey { get; init; } = string.Empty;
    public int Weight { get; init; }
    public int Exposures { get; init; }
    public int Conversions { get; init; }
    public decimal ConversionRate { get; init; }
    public decimal RevenuePerSubject { get; init; }
    public decimal TotalRevenue { get; init; }
    public decimal ExpectedShare { get; init; }
    public decimal ObservedShare { get; init; }
}

public sealed record ExperimentVariantComparisonDto
{
    public string ControlVariantKey { get; init; } = string.Empty;
    public string TreatmentVariantKey { get; init; } = string.Empty;
    public decimal ZScore { get; init; }
    public decimal PValue { get; init; }
    public decimal ConfidenceIntervalLower { get; init; }
    public decimal ConfidenceIntervalUpper { get; init; }
    public bool IsSignificant { get; init; }
}

public sealed record ExperimentResultsDto
{
    public Guid ExperimentId { get; init; }
    public string Key { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string PrimaryMetric { get; init; } = string.Empty;
    public int TotalExposures { get; init; }
    public int TotalConversions { get; init; }
    public decimal OverallConversionRate { get; init; }
    public bool SampleRatioMismatchWarning { get; init; }
    public bool MinimumSampleWarning { get; init; }
    public int MinimumSamplePerVariant { get; init; }
    public IReadOnlyList<ExperimentVariantResultDto> Variants { get; init; } = [];
    public IReadOnlyList<ExperimentVariantComparisonDto> Comparisons { get; init; } = [];
}

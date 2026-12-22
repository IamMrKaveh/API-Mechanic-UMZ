using Domain.Experiment.ValueObjects;

namespace Domain.Experiment.Entities;

public sealed class ExperimentExposure : Entity<ExperimentExposureId>
{
    private ExperimentExposure()
    { }

    public ExperimentId ExperimentId { get; private set; } = default!;
    public string SubjectKey { get; private set; } = string.Empty;
    public string VariantKey { get; private set; } = string.Empty;
    public DateTime ExposedAt { get; private set; }

    public static ExperimentExposure Create(
        ExperimentId experimentId,
        string subjectKey,
        string variantKey,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(subjectKey))
            throw new DomainException("شناسه سوژه الزامی است.");

        if (string.IsNullOrWhiteSpace(variantKey))
            throw new DomainException("کلید واریانت الزامی است.");

        return new ExperimentExposure
        {
            Id = ExperimentExposureId.NewId(),
            ExperimentId = experimentId,
            SubjectKey = subjectKey,
            VariantKey = variantKey,
            ExposedAt = now
        };
    }
}

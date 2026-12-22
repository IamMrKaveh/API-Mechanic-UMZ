namespace Domain.Experiment.ValueObjects;

public sealed record ExperimentExposureId : StronglyTypedId<ExperimentExposureId>
{
    private ExperimentExposureId(Guid value) : base(value) { }

    public static implicit operator Guid(ExperimentExposureId id) => id.Value;
}

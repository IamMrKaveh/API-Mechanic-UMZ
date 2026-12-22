namespace Domain.Experiment.ValueObjects;

public sealed record ExperimentId : StronglyTypedId<ExperimentId>
{
    private ExperimentId(Guid value) : base(value) { }

    public static implicit operator Guid(ExperimentId id) => id.Value;
}

namespace Domain.Experiment.ValueObjects;

public sealed record ExperimentConversionId : StronglyTypedId<ExperimentConversionId>
{
    private ExperimentConversionId(Guid value) : base(value) { }

    public static implicit operator Guid(ExperimentConversionId id) => id.Value;
}

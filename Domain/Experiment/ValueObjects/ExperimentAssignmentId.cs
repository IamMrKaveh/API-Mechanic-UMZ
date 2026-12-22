namespace Domain.Experiment.ValueObjects;

public sealed record ExperimentAssignmentId : StronglyTypedId<ExperimentAssignmentId>
{
    private ExperimentAssignmentId(Guid value) : base(value) { }

    public static implicit operator Guid(ExperimentAssignmentId id) => id.Value;
}

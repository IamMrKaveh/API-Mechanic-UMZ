using Domain.Experiment.ValueObjects;

namespace Domain.Experiment.Entities;

public sealed class ExperimentAssignment : Entity<ExperimentAssignmentId>
{
    private ExperimentAssignment()
    { }

    public ExperimentId ExperimentId { get; private set; } = default!;
    public string SubjectKey { get; private set; } = string.Empty;
    public string VariantKey { get; private set; } = string.Empty;
    public Guid? UserId { get; private set; }
    public string? GuestToken { get; private set; }
    public DateTime AssignedAt { get; private set; }

    public static ExperimentAssignment Create(
        ExperimentId experimentId,
        string subjectKey,
        string variantKey,
        Guid? userId,
        string? guestToken,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(subjectKey))
            throw new DomainException("شناسه سوژه الزامی است.");

        if (string.IsNullOrWhiteSpace(variantKey))
            throw new DomainException("کلید واریانت الزامی است.");

        return new ExperimentAssignment
        {
            Id = ExperimentAssignmentId.NewId(),
            ExperimentId = experimentId,
            SubjectKey = subjectKey,
            VariantKey = variantKey,
            UserId = userId,
            GuestToken = guestToken,
            AssignedAt = now
        };
    }

    public void AttachUser(Guid userId)
    {
        if (UserId.HasValue) return;

        UserId = userId;
    }
}

using Domain.Experiment.ValueObjects;

namespace Application.Experiment.Contracts;

public sealed record ExperimentSubject(Guid? UserId, string? GuestToken)
{
    public string SubjectKey => Domain.Experiment.Services.ExperimentAssignmentCalculator
        .BuildSubjectKey(UserId, GuestToken);

    public bool IsResolved => !string.IsNullOrWhiteSpace(SubjectKey);
}

public sealed record ResolvedAssignment(string ExperimentKey, string VariantKey, bool IsNew);

public interface IExperimentAssignmentService
{
    Task<IReadOnlyList<ResolvedAssignment>> ResolveAsync(
        ExperimentSubject subject,
        bool recordExposure,
        CancellationToken ct = default);

    Task RecordExposuresAsync(
        ExperimentSubject subject,
        IReadOnlyCollection<string> experimentKeys,
        CancellationToken ct = default);

    Task MergeGuestAssignmentsAsync(
        Guid userId,
        string guestToken,
        CancellationToken ct = default);
}

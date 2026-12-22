using Application.Experiment.Contracts;
using Domain.Experiment.Entities;
using Domain.Experiment.Enums;
using Domain.Experiment.Interfaces;
using Domain.Experiment.Services;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Experiment.Services;

public sealed class ExperimentAssignmentService(
    IExperimentRepository experimentRepository,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider) : IExperimentAssignmentService
{
    public async Task<IReadOnlyList<ResolvedAssignment>> ResolveAsync(
        ExperimentSubject subject,
        bool recordExposure,
        CancellationToken ct = default)
    {
        if (!subject.IsResolved)
            return [];

        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return [];

        var now = dateTimeProvider.UtcNow;
        var experiments = await experimentRepository.ListActiveAsync(now, ct);
        var resolved = new List<ResolvedAssignment>();

        foreach (var experiment in experiments)
        {
            var existing = await experimentRepository.GetAssignmentAsync(experiment.Id, subject.SubjectKey, ct);
            string? variantKey;
            var isNew = false;

            if (existing is not null)
            {
                variantKey = existing.VariantKey;
            }
            else
            {
                variantKey = ExperimentAssignmentCalculator.ResolveVariant(experiment, subject.SubjectKey);
                if (variantKey is null)
                    continue;

                var assignment = ExperimentAssignment.Create(
                    experiment.Id,
                    subject.SubjectKey,
                    variantKey,
                    subject.UserId,
                    subject.GuestToken,
                    now);

                isNew = await experimentRepository.TryAddAssignmentAsync(assignment, ct);

                if (!isNew)
                {
                    var persisted = await experimentRepository.GetAssignmentAsync(experiment.Id, subject.SubjectKey, ct);
                    if (persisted is null)
                        continue;

                    variantKey = persisted.VariantKey;
                }
            }

            if (recordExposure)
            {
                var exposure = ExperimentExposure.Create(experiment.Id, subject.SubjectKey, variantKey, now);
                await experimentRepository.TryAddExposureAsync(exposure, ct);
            }

            resolved.Add(new ResolvedAssignment(experiment.Key.Value, variantKey, isNew));
        }

        return resolved;
    }

    public async Task RecordExposuresAsync(
        ExperimentSubject subject,
        IReadOnlyCollection<string> experimentKeys,
        CancellationToken ct = default)
    {
        if (!subject.IsResolved || experimentKeys.Count == 0)
            return;

        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return;

        var now = dateTimeProvider.UtcNow;
        var assignments = await experimentRepository.ListAssignmentsAsync(subject.SubjectKey, ct);
        var experiments = await experimentRepository.ListAsync(ct);
        var byKey = experiments.ToDictionary(e => e.Key.Value, StringComparer.OrdinalIgnoreCase);

        foreach (var key in experimentKeys.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!byKey.TryGetValue(key, out var experiment))
                continue;

            var assignment = assignments.FirstOrDefault(a => a.ExperimentId == experiment.Id);
            if (assignment is null)
                continue;

            var exposure = ExperimentExposure.Create(experiment.Id, subject.SubjectKey, assignment.VariantKey, now);
            await experimentRepository.TryAddExposureAsync(exposure, ct);
        }
    }

    public async Task MergeGuestAssignmentsAsync(
        Guid userId,
        string guestToken,
        CancellationToken ct = default)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(guestToken))
            return;

        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return;

        var now = dateTimeProvider.UtcNow;
        var userSubjectKey = ExperimentAssignmentCalculator.BuildSubjectKey(userId, null);
        var guestAssignments = await experimentRepository.ListGuestAssignmentsAsync(guestToken.Trim(), ct);

        if (guestAssignments.Count == 0)
            return;

        foreach (var guestAssignment in guestAssignments)
        {
            var existing = await experimentRepository.GetAssignmentAsync(
                guestAssignment.ExperimentId,
                userSubjectKey,
                ct);

            if (existing is null)
            {
                var merged = ExperimentAssignment.Create(
                    guestAssignment.ExperimentId,
                    userSubjectKey,
                    guestAssignment.VariantKey,
                    userId,
                    null,
                    now);

                await experimentRepository.TryAddAssignmentAsync(merged, ct);
            }

            guestAssignment.AttachUser(userId);
            experimentRepository.UpdateAssignment(guestAssignment);

            var guestSubjectKey = ExperimentAssignmentCalculator.BuildSubjectKey(null, guestToken.Trim());
            if (!await experimentRepository.ExposureExistsAsync(guestAssignment.ExperimentId, guestSubjectKey, ct))
                continue;

            var exposure = ExperimentExposure.Create(
                guestAssignment.ExperimentId,
                userSubjectKey,
                guestAssignment.VariantKey,
                now);

            await experimentRepository.TryAddExposureAsync(exposure, ct);
        }
    }

    public static bool IsTrackable(ExperimentStatus status)
        => status is ExperimentStatus.Running or ExperimentStatus.Paused or ExperimentStatus.Completed;
}

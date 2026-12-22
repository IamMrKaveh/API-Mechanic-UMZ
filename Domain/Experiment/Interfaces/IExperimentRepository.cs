using Domain.Experiment.Entities;
using Domain.Experiment.ValueObjects;
using ExperimentEntity = Domain.Experiment.Aggregates.Experiment;

namespace Domain.Experiment.Interfaces;

public interface IExperimentRepository
{
    Task<ExperimentEntity?> GetByIdAsync(ExperimentId id, CancellationToken ct = default);

    Task<ExperimentEntity?> GetByKeyAsync(string key, CancellationToken ct = default);

    Task<IReadOnlyList<ExperimentEntity>> ListAsync(CancellationToken ct = default);

    Task<IReadOnlyList<ExperimentEntity>> ListActiveAsync(DateTime now, CancellationToken ct = default);

    Task<ExperimentAssignment?> GetAssignmentAsync(
        ExperimentId experimentId,
        string subjectKey,
        CancellationToken ct = default);

    Task<IReadOnlyList<ExperimentAssignment>> ListAssignmentsAsync(
        string subjectKey,
        CancellationToken ct = default);

    Task<IReadOnlyList<ExperimentAssignment>> ListGuestAssignmentsAsync(
        string guestToken,
        CancellationToken ct = default);

    Task<IReadOnlyList<ExperimentExposure>> ListExposuresAsync(
        ExperimentId experimentId,
        CancellationToken ct = default);

    Task<bool> ExposureExistsAsync(
        ExperimentId experimentId,
        string subjectKey,
        CancellationToken ct = default);

    Task<IReadOnlyList<ExperimentConversion>> ListConversionsAsync(
        ExperimentId experimentId,
        CancellationToken ct = default);

    Task AddAsync(ExperimentEntity experiment, CancellationToken ct = default);

    Task<bool> TryAddAssignmentAsync(ExperimentAssignment assignment, CancellationToken ct = default);

    Task<bool> TryAddExposureAsync(ExperimentExposure exposure, CancellationToken ct = default);

    Task<bool> TryAddConversionAsync(ExperimentConversion conversion, CancellationToken ct = default);

    void Update(ExperimentEntity experiment);

    void UpdateAssignment(ExperimentAssignment assignment);
}

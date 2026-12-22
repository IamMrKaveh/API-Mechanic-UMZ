using Domain.Experiment.Aggregates;
using Domain.Experiment.Entities;
using Domain.Experiment.Enums;
using Domain.Experiment.Interfaces;
using Domain.Experiment.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Experiment.Repositories;

public sealed class ExperimentRepository(DBContext context) : IExperimentRepository
{
    public Task<Domain.Experiment.Aggregates.Experiment?> GetByIdAsync(ExperimentId id, CancellationToken ct = default)
        => context.Experiments
            .Include(e => e.Variants)
            .FirstOrDefaultAsync(e => e.Id == id, ct);

    public Task<Domain.Experiment.Aggregates.Experiment?> GetByKeyAsync(string key, CancellationToken ct = default)
        => context.Experiments
            .Include(e => e.Variants)
            .FirstOrDefaultAsync(e => e.Key == ExperimentKey.Create(key), ct);

    public async Task<IReadOnlyList<Domain.Experiment.Aggregates.Experiment>> ListAsync(CancellationToken ct = default)
        => await context.Experiments
            .Include(e => e.Variants)
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Domain.Experiment.Aggregates.Experiment>> ListActiveAsync(
        DateTime now,
        CancellationToken ct = default)
        => await context.Experiments
            .Include(e => e.Variants)
            .Where(e => e.Status == ExperimentStatus.Running
                && (e.StartAt == null || e.StartAt <= now)
                && (e.EndAt == null || e.EndAt > now))
            .ToListAsync(ct);

    public Task<ExperimentAssignment?> GetAssignmentAsync(
        ExperimentId experimentId,
        string subjectKey,
        CancellationToken ct = default)
        => context.ExperimentAssignments
            .FirstOrDefaultAsync(a => a.ExperimentId == experimentId && a.SubjectKey == subjectKey, ct);

    public async Task<IReadOnlyList<ExperimentAssignment>> ListAssignmentsAsync(
        string subjectKey,
        CancellationToken ct = default)
        => await context.ExperimentAssignments
            .Where(a => a.SubjectKey == subjectKey)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ExperimentAssignment>> ListGuestAssignmentsAsync(
        string guestToken,
        CancellationToken ct = default)
        => await context.ExperimentAssignments
            .Where(a => a.GuestToken == guestToken)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ExperimentExposure>> ListExposuresAsync(
        ExperimentId experimentId,
        CancellationToken ct = default)
        => await context.ExperimentExposures
            .Where(e => e.ExperimentId == experimentId)
            .ToListAsync(ct);

    public Task<bool> ExposureExistsAsync(
        ExperimentId experimentId,
        string subjectKey,
        CancellationToken ct = default)
        => context.ExperimentExposures
            .AnyAsync(e => e.ExperimentId == experimentId && e.SubjectKey == subjectKey, ct);

    public async Task<IReadOnlyList<ExperimentConversion>> ListConversionsAsync(
        ExperimentId experimentId,
        CancellationToken ct = default)
        => await context.ExperimentConversions
            .Where(c => c.ExperimentId == experimentId)
            .ToListAsync(ct);

    public async Task AddAsync(Domain.Experiment.Aggregates.Experiment experiment, CancellationToken ct = default)
        => await context.Experiments.AddAsync(experiment, ct);

    public async Task<bool> TryAddAssignmentAsync(ExperimentAssignment assignment, CancellationToken ct = default)
        => await TryAddUniqueAsync(assignment, ct);

    public async Task<bool> TryAddExposureAsync(ExperimentExposure exposure, CancellationToken ct = default)
        => await TryAddUniqueAsync(exposure, ct);

    public async Task<bool> TryAddConversionAsync(ExperimentConversion conversion, CancellationToken ct = default)
        => await TryAddUniqueAsync(conversion, ct);

    public void Update(Domain.Experiment.Aggregates.Experiment experiment)
        => context.Experiments.Update(experiment);

    public void UpdateAssignment(ExperimentAssignment assignment)
        => context.ExperimentAssignments.Update(assignment);

    private async Task<bool> TryAddUniqueAsync<TEntity>(TEntity entity, CancellationToken ct)
        where TEntity : class
    {
        await context.Set<TEntity>().AddAsync(entity, ct);

        try
        {
            await context.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            context.Entry(entity).State = EntityState.Detached;
            return false;
        }
    }
}

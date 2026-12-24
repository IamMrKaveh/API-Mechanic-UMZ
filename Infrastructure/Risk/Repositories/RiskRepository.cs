using Domain.Order.ValueObjects;
using Domain.Risk.Aggregates;
using Domain.Risk.Enums;
using Domain.Risk.Interfaces;
using Domain.Risk.ValueObjects;

namespace Infrastructure.Risk.Repositories;

public sealed class RiskRepository(DBContext context) : IRiskRepository
{
    public Task<OrderRiskAssessment?> GetAssessmentByOrderAsync(
        OrderId orderId,
        CancellationToken ct = default)
        => context.OrderRiskAssessments
            .FirstOrDefaultAsync(a => a.OrderId == orderId, ct);

    public Task<OrderRiskAssessment?> GetAssessmentByIdAsync(
        OrderRiskAssessmentId id,
        CancellationToken ct = default)
        => context.OrderRiskAssessments
            .FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task AddAssessmentAsync(OrderRiskAssessment assessment, CancellationToken ct = default)
        => await context.OrderRiskAssessments.AddAsync(assessment, ct);

    public void UpdateAssessment(OrderRiskAssessment assessment)
        => context.OrderRiskAssessments.Update(assessment);

    public async Task<IReadOnlyList<OrderRiskAssessment>> ListPendingAsync(
        int limit,
        int maxAttempts,
        CancellationToken ct = default)
        => await context.OrderRiskAssessments
            .Where(a => a.Status == OrderRiskStatus.Pending && a.AttemptCount < maxAttempts)
            .OrderBy(a => a.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<OrderRiskAssessment>> ListLabelledAsync(
        int limit,
        CancellationToken ct = default)
        => await context.OrderRiskAssessments
            .Where(a => (a.Status == OrderRiskStatus.Approved || a.Status == OrderRiskStatus.Rejected)
                && a.FeatureVector != string.Empty)
            .OrderByDescending(a => a.ReviewedAt)
            .Take(limit)
            .ToListAsync(ct);

    public Task<int> CountLabelledAsync(CancellationToken ct = default)
        => context.OrderRiskAssessments
            .CountAsync(
                a => (a.Status == OrderRiskStatus.Approved || a.Status == OrderRiskStatus.Rejected)
                    && a.FeatureVector != string.Empty,
                ct);

    public async Task<IReadOnlyList<OrderRiskAssessment>> ListExpiredAsync(
        DateTime cutoff,
        int limit,
        CancellationToken ct = default)
        => await context.OrderRiskAssessments
            .Where(a => a.CreatedAt < cutoff && a.Status != OrderRiskStatus.Held)
            .OrderBy(a => a.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);

    public void RemoveAssessments(IEnumerable<OrderRiskAssessment> assessments)
        => context.OrderRiskAssessments.RemoveRange(assessments);

    public Task<RiskSettings?> GetSettingsAsync(CancellationToken ct = default)
        => context.RiskSettings
            .OrderBy(s => s.CreatedAt)
            .FirstOrDefaultAsync(ct);

    public async Task AddSettingsAsync(RiskSettings settings, CancellationToken ct = default)
        => await context.RiskSettings.AddAsync(settings, ct);

    public Task<RiskModel?> GetLatestModelAsync(CancellationToken ct = default)
        => context.RiskModels
            .OrderByDescending(m => m.VersionNumber)
            .FirstOrDefaultAsync(ct);

    public Task<RiskModel?> GetOperativeModelAsync(CancellationToken ct = default)
        => context.RiskModels
            .Where(m => m.IsOperative)
            .OrderByDescending(m => m.VersionNumber)
            .FirstOrDefaultAsync(ct);

    public Task<RiskModel?> GetModelByIdAsync(RiskModelId id, CancellationToken ct = default)
        => context.RiskModels
            .FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<RiskModel>> ListModelsAsync(CancellationToken ct = default)
        => await context.RiskModels
            .OrderByDescending(m => m.VersionNumber)
            .ToListAsync(ct);

    public async Task AddModelAsync(RiskModel model, CancellationToken ct = default)
        => await context.RiskModels.AddAsync(model, ct);

    public void UpdateModel(RiskModel model)
        => context.RiskModels.Update(model);
}

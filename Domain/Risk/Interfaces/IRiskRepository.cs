using Domain.Order.ValueObjects;
using Domain.Risk.Aggregates;
using Domain.Risk.ValueObjects;

namespace Domain.Risk.Interfaces;

public interface IRiskRepository
{
    Task<OrderRiskAssessment?> GetAssessmentByOrderAsync(OrderId orderId, CancellationToken ct = default);

    Task<OrderRiskAssessment?> GetAssessmentByIdAsync(OrderRiskAssessmentId id, CancellationToken ct = default);

    Task AddAssessmentAsync(OrderRiskAssessment assessment, CancellationToken ct = default);

    void UpdateAssessment(OrderRiskAssessment assessment);

    Task<IReadOnlyList<OrderRiskAssessment>> ListPendingAsync(
        int limit,
        int maxAttempts,
        CancellationToken ct = default);

    Task<IReadOnlyList<OrderRiskAssessment>> ListLabelledAsync(int limit, CancellationToken ct = default);

    Task<int> CountLabelledAsync(CancellationToken ct = default);

    Task<IReadOnlyList<OrderRiskAssessment>> ListExpiredAsync(
        DateTime cutoff,
        int limit,
        CancellationToken ct = default);

    void RemoveAssessments(IEnumerable<OrderRiskAssessment> assessments);

    Task<RiskSettings?> GetSettingsAsync(CancellationToken ct = default);

    Task AddSettingsAsync(RiskSettings settings, CancellationToken ct = default);

    Task<RiskModel?> GetLatestModelAsync(CancellationToken ct = default);

    Task<RiskModel?> GetOperativeModelAsync(CancellationToken ct = default);

    Task<RiskModel?> GetModelByIdAsync(RiskModelId id, CancellationToken ct = default);

    Task<IReadOnlyList<RiskModel>> ListModelsAsync(CancellationToken ct = default);

    Task AddModelAsync(RiskModel model, CancellationToken ct = default);

    void UpdateModel(RiskModel model);
}

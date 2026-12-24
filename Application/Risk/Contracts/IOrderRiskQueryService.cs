using Application.Risk.Features.Shared;

namespace Application.Risk.Contracts;

public interface IOrderRiskQueryService
{
    Task<IReadOnlyList<OrderRiskAssessmentDto>> GetAssessmentsAsync(
        string? status,
        CancellationToken ct = default);

    Task<OrderRiskAssessmentDto?> GetAssessmentByIdAsync(Guid id, CancellationToken ct = default);

    Task<RiskSettingsDto> GetSettingsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<RiskModelDto>> GetModelsAsync(CancellationToken ct = default);
}

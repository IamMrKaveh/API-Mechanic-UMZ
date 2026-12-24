using Application.Risk.Contracts;
using Application.Risk.Features.Shared;
using Domain.Risk.Enums;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Risk.Features.Queries.GetRiskAssessments;

public sealed record GetRiskAssessmentsQuery(string? Status) : IQuery<IReadOnlyList<OrderRiskAssessmentDto>>;

public sealed class GetRiskAssessmentsHandler(
    IOrderRiskQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetRiskAssessmentsQuery, IReadOnlyList<OrderRiskAssessmentDto>>
{
    public async Task<ServiceResult<IReadOnlyList<OrderRiskAssessmentDto>>> Handle(
        GetRiskAssessmentsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
        {
            return ServiceResult<IReadOnlyList<OrderRiskAssessmentDto>>.Failure(
                "قابلیت امتیازدهی ریسک غیرفعال است.");
        }

        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<OrderRiskStatus>(request.Status.Trim(), ignoreCase: true, out var parsed))
            {
                return ServiceResult<IReadOnlyList<OrderRiskAssessmentDto>>.Validation(
                    "وضعیت ارزیابی ریسک نامعتبر است.");
            }

            status = parsed.ToString();
        }

        return ServiceResult<IReadOnlyList<OrderRiskAssessmentDto>>.Success(
            await queryService.GetAssessmentsAsync(status, ct));
    }
}

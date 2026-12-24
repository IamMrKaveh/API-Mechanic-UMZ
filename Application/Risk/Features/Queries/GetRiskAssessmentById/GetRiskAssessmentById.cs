using Application.Risk.Contracts;
using Application.Risk.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Risk.Features.Queries.GetRiskAssessmentById;

public sealed record GetRiskAssessmentByIdQuery(Guid Id) : IQuery<OrderRiskAssessmentDto>;

public sealed class GetRiskAssessmentByIdHandler(
    IOrderRiskQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetRiskAssessmentByIdQuery, OrderRiskAssessmentDto>
{
    public async Task<ServiceResult<OrderRiskAssessmentDto>> Handle(
        GetRiskAssessmentByIdQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return ServiceResult<OrderRiskAssessmentDto>.Failure("قابلیت امتیازدهی ریسک غیرفعال است.");

        var assessment = await queryService.GetAssessmentByIdAsync(request.Id, ct);
        if (assessment is null)
            return ServiceResult<OrderRiskAssessmentDto>.NotFound("ارزیابی ریسک یافت نشد.");

        return ServiceResult<OrderRiskAssessmentDto>.Success(assessment);
    }
}

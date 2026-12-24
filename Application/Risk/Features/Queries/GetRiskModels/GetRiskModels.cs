using Application.Risk.Contracts;
using Application.Risk.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Risk.Features.Queries.GetRiskModels;

public sealed record GetRiskModelsQuery : IQuery<IReadOnlyList<RiskModelDto>>;

public sealed class GetRiskModelsHandler(
    IOrderRiskQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetRiskModelsQuery, IReadOnlyList<RiskModelDto>>
{
    public async Task<ServiceResult<IReadOnlyList<RiskModelDto>>> Handle(
        GetRiskModelsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
        {
            return ServiceResult<IReadOnlyList<RiskModelDto>>.Failure(
                "قابلیت امتیازدهی ریسک غیرفعال است.");
        }

        return ServiceResult<IReadOnlyList<RiskModelDto>>.Success(
            await queryService.GetModelsAsync(ct));
    }
}

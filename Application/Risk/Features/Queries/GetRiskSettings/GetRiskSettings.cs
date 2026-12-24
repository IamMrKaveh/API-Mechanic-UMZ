using Application.Risk.Contracts;
using Application.Risk.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Risk.Features.Queries.GetRiskSettings;

public sealed record GetRiskSettingsQuery : IQuery<RiskSettingsDto>;

public sealed class GetRiskSettingsHandler(
    IOrderRiskQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetRiskSettingsQuery, RiskSettingsDto>
{
    public async Task<ServiceResult<RiskSettingsDto>> Handle(
        GetRiskSettingsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return ServiceResult<RiskSettingsDto>.Failure("قابلیت امتیازدهی ریسک غیرفعال است.");

        return ServiceResult<RiskSettingsDto>.Success(await queryService.GetSettingsAsync(ct));
    }
}

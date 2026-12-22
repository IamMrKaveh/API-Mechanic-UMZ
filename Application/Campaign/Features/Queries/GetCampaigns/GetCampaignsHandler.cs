using Application.Campaign.Features.Commands;
using Application.Campaign.Features.Shared;
using Domain.Campaign.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Campaign.Features.Queries.GetCampaigns;

public sealed record GetCampaignsQuery : IQuery<IReadOnlyList<CampaignDto>>;

public sealed class GetCampaignsHandler(
    ICampaignRepository campaignRepository,
    IFeatureManager featureManager)
    : IQueryHandler<GetCampaignsQuery, IReadOnlyList<CampaignDto>>
{
    public async Task<ServiceResult<IReadOnlyList<CampaignDto>>> Handle(
        GetCampaignsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.FlashSales))
            return ServiceResult<IReadOnlyList<CampaignDto>>.Failure("قابلیت کمپین و فروش شگفت‌انگیز غیرفعال است.");

        var campaigns = await campaignRepository.ListAsync(ct);

        return ServiceResult<IReadOnlyList<CampaignDto>>.Success(
            campaigns.Select(CampaignMapper.ToDto).ToList());
    }
}

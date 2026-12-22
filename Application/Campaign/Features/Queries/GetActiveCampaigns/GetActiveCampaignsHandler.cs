using Application.Campaign.Features.Commands;
using Application.Campaign.Features.Shared;
using Domain.Campaign.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Campaign.Features.Queries.GetActiveCampaigns;

public sealed record GetActiveCampaignsQuery : IQuery<IReadOnlyList<CampaignDto>>;

public sealed class GetActiveCampaignsHandler(
    ICampaignRepository campaignRepository,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetActiveCampaignsQuery, IReadOnlyList<CampaignDto>>
{
    public async Task<ServiceResult<IReadOnlyList<CampaignDto>>> Handle(
        GetActiveCampaignsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.FlashSales))
            return ServiceResult<IReadOnlyList<CampaignDto>>.Success([]);

        var campaigns = await campaignRepository.ListActiveAsync(dateTimeProvider.UtcNow, ct);

        return ServiceResult<IReadOnlyList<CampaignDto>>.Success(
            campaigns.Select(CampaignMapper.ToDto).ToList());
    }
}

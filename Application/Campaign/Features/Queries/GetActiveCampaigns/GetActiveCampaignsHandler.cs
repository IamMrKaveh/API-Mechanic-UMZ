using Application.Campaign.Features.Commands;
using Application.Loyalty.Contracts;
using Application.Campaign.Features.Shared;
using Domain.Campaign.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Campaign.Features.Queries.GetActiveCampaigns;

public sealed record GetActiveCampaignsQuery : IQuery<IReadOnlyList<CampaignDto>>;

public sealed class GetActiveCampaignsHandler(
    ICampaignRepository campaignRepository,
    ILoyaltyService loyaltyService,
    ICurrentUserService currentUserService,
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

        var now = dateTimeProvider.UtcNow;
        var campaigns = await campaignRepository.ListActiveAsync(now, ct);

        var earlyAccessHours = await loyaltyService.GetEarlyAccessHoursAsync(currentUserService.UserId, ct);
        if (earlyAccessHours > 0)
        {
            var upcoming = await campaignRepository.ListActiveAsync(now.AddHours(earlyAccessHours), ct);
            campaigns = campaigns
                .Concat(upcoming.Where(c => c.StartAt > now))
                .DistinctBy(c => c.Id)
                .ToList();
        }

        return ServiceResult<IReadOnlyList<CampaignDto>>.Success(
            campaigns.Select(CampaignMapper.ToDto).ToList());
    }
}

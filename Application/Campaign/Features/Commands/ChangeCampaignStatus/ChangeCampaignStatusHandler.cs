using Application.Campaign.Features.Shared;
using Domain.Campaign.Interfaces;
using Domain.Campaign.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Campaign.Features.Commands.ChangeCampaignStatus;

public sealed class ChangeCampaignStatusHandler(
    ICampaignRepository campaignRepository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<ChangeCampaignStatusCommand, CampaignDto>
{
    public async Task<ServiceResult<CampaignDto>> Handle(
        ChangeCampaignStatusCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.FlashSales))
            return ServiceResult<CampaignDto>.Failure("قابلیت کمپین و فروش شگفت‌انگیز غیرفعال است.");

        var campaign = await campaignRepository.GetByIdAsync(CampaignId.From(request.Id), ct);
        if (campaign is null)
            return ServiceResult<CampaignDto>.NotFound("کمپین یافت نشد.");

        var now = dateTimeProvider.UtcNow;

        try
        {
            switch (request.Action.ToLowerInvariant())
            {
                case "start":
                    campaign.MarkStarted(now);
                    break;
                case "end":
                    campaign.MarkEnded(now);
                    break;
                case "cancel":
                    campaign.Cancel(now);
                    break;
                default:
                    return ServiceResult<CampaignDto>.Failure("عملیات نامعتبر است.");
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<CampaignDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        campaignRepository.Update(campaign);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<CampaignDto>.Success(CampaignMapper.ToDto(campaign));
    }
}

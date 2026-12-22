using Application.Campaign.Features.Shared;
using Domain.Campaign.Enums;
using Domain.Campaign.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using CampaignEntity = Domain.Campaign.Aggregates.Campaign;

namespace Application.Campaign.Features.Commands.CreateCampaign;

public sealed class CreateCampaignHandler(
    ICampaignRepository campaignRepository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CreateCampaignCommand, CampaignDto>
{
    public async Task<ServiceResult<CampaignDto>> Handle(CreateCampaignCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.FlashSales))
            return ServiceResult<CampaignDto>.Failure("قابلیت کمپین و فروش شگفت‌انگیز غیرفعال است.");

        var targets = request.Targets
            .Select(t => (Enum.Parse<CampaignTargetType>(t.TargetType, ignoreCase: true), t.TargetId))
            .ToList();

        var quotas = request.Quotas.Select(q => (q.VariantId, q.Quota)).ToList();

        CampaignEntity campaign;
        try
        {
            campaign = CampaignEntity.Create(
                request.Name,
                request.Description,
                request.StartAt,
                request.EndAt,
                request.Priority,
                Enum.Parse<CampaignDiscountType>(request.DiscountType, ignoreCase: true),
                request.DiscountValue,
                request.PerUserLimit,
                request.AllowDiscountCodes,
                targets,
                quotas,
                dateTimeProvider.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<CampaignDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        await campaignRepository.AddAsync(campaign, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<CampaignDto>.Success(CampaignMapper.ToDto(campaign));
    }
}

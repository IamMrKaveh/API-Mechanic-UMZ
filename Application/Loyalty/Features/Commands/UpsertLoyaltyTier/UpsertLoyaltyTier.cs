using Application.Loyalty.Contracts;
using Application.Loyalty.Features.Shared;
using Domain.Loyalty.Aggregates;
using Domain.Loyalty.Interfaces;
using Domain.Loyalty.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Loyalty.Features.Commands.UpsertLoyaltyTier;

public sealed record UpsertLoyaltyTierCommand(
    Guid? Id,
    string Name,
    decimal MinSpend,
    decimal EarnMultiplier,
    bool FreeShipping,
    int EarlyCampaignAccessHours) : ICommand<LoyaltyTierDto>;

public sealed class UpsertLoyaltyTierHandler(
    ILoyaltyRepository repository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<UpsertLoyaltyTierCommand, LoyaltyTierDto>
{
    public async Task<ServiceResult<LoyaltyTierDto>> Handle(
        UpsertLoyaltyTierCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult<LoyaltyTierDto>.Failure("قابلیت باشگاه مشتریان غیرفعال است.");

        var now = dateTimeProvider.UtcNow;
        LoyaltyTier tier;

        if (request.Id.HasValue)
        {
            var existing = await repository.GetTierByIdAsync(LoyaltyTierId.From(request.Id.Value), ct);
            if (existing is null)
                return ServiceResult<LoyaltyTierDto>.NotFound("سطح وفاداری یافت نشد.");

            try
            {
                existing.Update(
                    request.Name,
                    request.MinSpend,
                    request.EarnMultiplier,
                    request.FreeShipping,
                    request.EarlyCampaignAccessHours,
                    now);
            }
            catch (DomainException ex)
            {
                return ServiceResult<LoyaltyTierDto>.Failure(ex.Message, ErrorType.BusinessRule);
            }

            repository.UpdateTier(existing);
            tier = existing;
        }
        else
        {
            try
            {
                tier = LoyaltyTier.Create(
                    request.Name,
                    request.MinSpend,
                    request.EarnMultiplier,
                    request.FreeShipping,
                    request.EarlyCampaignAccessHours,
                    now);
            }
            catch (DomainException ex)
            {
                return ServiceResult<LoyaltyTierDto>.Failure(ex.Message, ErrorType.BusinessRule);
            }

            await repository.AddTierAsync(tier, ct);
        }

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<LoyaltyTierDto>.Success(LoyaltyMapper.ToDto(tier));
    }
}

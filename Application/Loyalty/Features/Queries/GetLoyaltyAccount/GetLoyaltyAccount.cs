using Application.Loyalty.Contracts;
using Application.Loyalty.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Loyalty.Features.Queries.GetLoyaltyAccount;

public sealed record GetLoyaltyAccountQuery : IQuery<LoyaltyAccountDto>;

public sealed class GetLoyaltyAccountHandler(
    ILoyaltyQueryService queryService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager)
    : IQueryHandler<GetLoyaltyAccountQuery, LoyaltyAccountDto>
{
    public async Task<ServiceResult<LoyaltyAccountDto>> Handle(
        GetLoyaltyAccountQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult<LoyaltyAccountDto>.Failure("قابلیت باشگاه مشتریان غیرفعال است.");

        if (currentUserService.UserId is null)
            return ServiceResult<LoyaltyAccountDto>.Unauthorized("کاربر احراز هویت نشده است.");

        return ServiceResult<LoyaltyAccountDto>.Success(
            await queryService.GetAccountAsync(currentUserService.UserId.Value, ct));
    }
}

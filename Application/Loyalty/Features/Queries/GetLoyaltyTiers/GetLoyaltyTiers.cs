using Application.Loyalty.Contracts;
using Application.Loyalty.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Loyalty.Features.Queries.GetLoyaltyTiers;

public sealed record GetLoyaltyTiersQuery : IQuery<IReadOnlyList<LoyaltyTierDto>>;

public sealed class GetLoyaltyTiersHandler(
    ILoyaltyQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetLoyaltyTiersQuery, IReadOnlyList<LoyaltyTierDto>>
{
    public async Task<ServiceResult<IReadOnlyList<LoyaltyTierDto>>> Handle(
        GetLoyaltyTiersQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult<IReadOnlyList<LoyaltyTierDto>>.Failure("قابلیت باشگاه مشتریان غیرفعال است.");

        return ServiceResult<IReadOnlyList<LoyaltyTierDto>>.Success(
            await queryService.GetTiersAsync(ct));
    }
}

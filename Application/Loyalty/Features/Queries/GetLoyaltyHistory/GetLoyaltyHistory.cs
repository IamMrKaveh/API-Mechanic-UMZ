using Application.Loyalty.Contracts;
using Application.Loyalty.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Loyalty.Features.Queries.GetLoyaltyHistory;

public sealed record GetLoyaltyHistoryQuery(int Page, int PageSize) : IQuery<IReadOnlyList<LoyaltyEntryDto>>;

public sealed class GetLoyaltyHistoryHandler(
    ILoyaltyQueryService queryService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager)
    : IQueryHandler<GetLoyaltyHistoryQuery, IReadOnlyList<LoyaltyEntryDto>>
{
    public async Task<ServiceResult<IReadOnlyList<LoyaltyEntryDto>>> Handle(
        GetLoyaltyHistoryQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult<IReadOnlyList<LoyaltyEntryDto>>.Failure("قابلیت باشگاه مشتریان غیرفعال است.");

        if (currentUserService.UserId is null)
            return ServiceResult<IReadOnlyList<LoyaltyEntryDto>>.Unauthorized("کاربر احراز هویت نشده است.");

        return ServiceResult<IReadOnlyList<LoyaltyEntryDto>>.Success(
            await queryService.GetHistoryAsync(
                currentUserService.UserId.Value,
                request.Page,
                request.PageSize,
                ct));
    }
}

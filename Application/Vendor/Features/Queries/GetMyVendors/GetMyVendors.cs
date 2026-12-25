using Application.Vendor.Contracts;
using Application.Vendor.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Vendor.Features.Queries.GetMyVendors;

public sealed record GetMyVendorsQuery : IQuery<IReadOnlyList<VendorDto>>;

public sealed class GetMyVendorsHandler(
    IVendorQueryService queryService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager)
    : IQueryHandler<GetMyVendorsQuery, IReadOnlyList<VendorDto>>
{
    public async Task<ServiceResult<IReadOnlyList<VendorDto>>> Handle(GetMyVendorsQuery request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Marketplace))
            return ServiceResult<IReadOnlyList<VendorDto>>.Failure(VendorCommandRules.DisabledMessage);

        if (currentUserService.UserId is not { } userId || userId == Guid.Empty)
            return ServiceResult<IReadOnlyList<VendorDto>>.Unauthorized();

        return ServiceResult<IReadOnlyList<VendorDto>>.Success(
            await queryService.ListForUserAsync(userId, ct));
    }
}

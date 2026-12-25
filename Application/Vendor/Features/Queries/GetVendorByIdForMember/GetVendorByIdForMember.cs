using Application.Vendor.Contracts;
using Application.Vendor.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Vendor.Features.Queries.GetVendorByIdForMember;

public sealed record GetVendorByIdForMemberQuery(Guid Id) : IQuery<VendorDto>;

public sealed class GetVendorByIdForMemberHandler(
    IVendorQueryService queryService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager)
    : IQueryHandler<GetVendorByIdForMemberQuery, VendorDto>
{
    public async Task<ServiceResult<VendorDto>> Handle(GetVendorByIdForMemberQuery request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Marketplace))
            return ServiceResult<VendorDto>.Failure(VendorCommandRules.DisabledMessage);

        if (request.Id == Guid.Empty)
            return ServiceResult<VendorDto>.Validation("شناسه فروشنده الزامی است.");

        if (currentUserService.UserId is not { } userId || userId == Guid.Empty)
            return ServiceResult<VendorDto>.Unauthorized();

        var dto = await queryService.GetByIdAsync(request.Id, ct);
        if (dto is null)
            return ServiceResult<VendorDto>.NotFound("فروشنده یافت نشد.");

        if (!currentUserService.IsAdmin && !dto.Members.Any(m => m.UserId == userId))
            return ServiceResult<VendorDto>.NotFound("فروشنده یافت نشد.");

        return ServiceResult<VendorDto>.Success(dto);
    }
}

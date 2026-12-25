using Application.Vendor.Contracts;
using Application.Vendor.Features.Shared;
using Domain.Vendor.Enums;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Vendor.Features.Queries.GetAdminVendors;

public sealed record GetAdminVendorsQuery(string? Status, string? Search) : IQuery<IReadOnlyList<VendorDto>>;

public sealed class GetAdminVendorsHandler(
    IVendorQueryService queryService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager)
    : IQueryHandler<GetAdminVendorsQuery, IReadOnlyList<VendorDto>>
{
    public async Task<ServiceResult<IReadOnlyList<VendorDto>>> Handle(GetAdminVendorsQuery request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Marketplace))
            return ServiceResult<IReadOnlyList<VendorDto>>.Failure(VendorCommandRules.DisabledMessage);

        if (!currentUserService.IsAdmin)
            return ServiceResult<IReadOnlyList<VendorDto>>.Forbidden("فقط مدیر می‌تواند فهرست فروشندگان را مشاهده کند.");

        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<VendorStatus>(request.Status.Trim(), ignoreCase: true, out var parsed) ||
                !Enum.IsDefined(parsed))
            {
                return ServiceResult<IReadOnlyList<VendorDto>>.Validation("وضعیت فروشنده نامعتبر است.");
            }

            status = parsed.ToString();
        }

        return ServiceResult<IReadOnlyList<VendorDto>>.Success(
            await queryService.ListAsync(status, request.Search, ct));
    }
}

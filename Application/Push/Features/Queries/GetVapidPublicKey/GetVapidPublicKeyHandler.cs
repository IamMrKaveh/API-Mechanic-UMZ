using Application.Push.Features.Shared;
using Application.Push.Options;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Push.Features.Queries.GetVapidPublicKey;

public sealed record GetVapidPublicKeyQuery : IQuery<VapidPublicKeyDto>;

public sealed class GetVapidPublicKeyHandler(
    IOptions<VapidOptions> options,
    IFeatureManager featureManager)
    : IQueryHandler<GetVapidPublicKeyQuery, VapidPublicKeyDto>
{
    public async Task<ServiceResult<VapidPublicKeyDto>> Handle(GetVapidPublicKeyQuery request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.WebPush))
            return ServiceResult<VapidPublicKeyDto>.NotFound("اعلان مرورگر غیرفعال است.");

        return ServiceResult<VapidPublicKeyDto>.Success(
            new VapidPublicKeyDto(options.Value.PublicKey));
    }
}

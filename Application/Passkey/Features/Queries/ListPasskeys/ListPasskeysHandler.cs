using Application.Passkey.Features.Shared;
using Domain.Security.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Passkey.Features.Queries.ListPasskeys;

public sealed record ListPasskeysQuery : IQuery<IReadOnlyList<PasskeyCredentialDto>>;

public sealed class ListPasskeysHandler(
    IAdminPasskeyCredentialRepository repository,
    ICurrentUserService currentUser,
    IFeatureManager featureManager)
    : IQueryHandler<ListPasskeysQuery, IReadOnlyList<PasskeyCredentialDto>>
{
    public async Task<ServiceResult<IReadOnlyList<PasskeyCredentialDto>>> Handle(
        ListPasskeysQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AdminPasskey))
            return ServiceResult<IReadOnlyList<PasskeyCredentialDto>>.NotFound("ورود امن ادمین غیرفعال است.");

        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return ServiceResult<IReadOnlyList<PasskeyCredentialDto>>.Unauthorized("کاربر احراز هویت نشده است.");

        if (!currentUser.IsAdmin)
            return ServiceResult<IReadOnlyList<PasskeyCredentialDto>>.Forbidden("فقط ادمین به کلیدهای دسترسی دسترسی دارد.");

        var credentials = await repository.ListByUserIdAsync(UserId.From(currentUser.UserId.Value), ct);
        var result = credentials
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new PasskeyCredentialDto(
                c.Id.Value,
                c.Name,
                c.AaGuid,
                c.CreatedAt,
                c.LastUsedAt,
                c.SignCount))
            .ToList();

        return ServiceResult<IReadOnlyList<PasskeyCredentialDto>>.Success(result);
    }
}

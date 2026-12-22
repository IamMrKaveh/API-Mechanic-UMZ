using Application.Passkey.Contracts;
using Application.Passkey.Features.Shared;
using Application.Passkey.Options;
using Application.Passkey.Services;
using Domain.Security.Interfaces;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Passkey.Features.Commands.BeginPasskeyRegistration;

public sealed record BeginPasskeyRegistrationCommand : ICommand<PasskeyRegistrationOptionsDto>;

public sealed class BeginPasskeyRegistrationHandler(
    IAdminPasskeyCredentialRepository repository,
    IUserRepository userRepository,
    IPasskeyChallengeStore challengeStore,
    IPasskeyService passkeyService,
    ICurrentUserService currentUser,
    IFeatureManager featureManager,
    IOptions<PasskeyOptions> options,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<BeginPasskeyRegistrationCommand, PasskeyRegistrationOptionsDto>
{
    private readonly PasskeyOptions _options = options.Value;

    public async Task<ServiceResult<PasskeyRegistrationOptionsDto>> Handle(
        BeginPasskeyRegistrationCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AdminPasskey))
            return ServiceResult<PasskeyRegistrationOptionsDto>.NotFound("ورود امن ادمین غیرفعال است.");

        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
            return ServiceResult<PasskeyRegistrationOptionsDto>.Unauthorized("کاربر احراز هویت نشده است.");

        if (!currentUser.IsAdmin)
            return ServiceResult<PasskeyRegistrationOptionsDto>.Forbidden("فقط ادمین می‌تواند کلید دسترسی ثبت کند.");

        if (!PasskeyAccess.IsRecentlyAuthenticated(
                currentUser.AuthenticatedAt,
                dateTimeProvider.UtcNow,
                _options.ReauthWindowMinutes))
            return ServiceResult<PasskeyRegistrationOptionsDto>.Forbidden(
                "برای ثبت کلید دسترسی باید در پنج دقیقه گذشته وارد شده باشید.");

        var userId = UserId.From(currentUser.UserId.Value);
        var user = await userRepository.GetByIdAsync(userId, ct);
        if (user is null)
            return ServiceResult<PasskeyRegistrationOptionsDto>.Unauthorized("کاربر یافت نشد.");

        var existing = await repository.ListByUserIdAsync(userId, ct);
        var exclude = existing
            .Select(c => new PasskeyCredentialDescriptorDto("public-key", c.CredentialId))
            .ToList();

        var flowId = Guid.NewGuid().ToString("N");
        var userName = user.PhoneNumber?.Value ?? user.Email.Value;
        var displayName = string.IsNullOrWhiteSpace(user.FullName.ToString())
            ? userName
            : user.FullName.ToString();

        var result = passkeyService.CreateRegistrationOptions(flowId, userId.Value, userName, displayName, exclude);

        await challengeStore.StoreAsync(
            $"passkey:register:{flowId}",
            result.SerializedOptions,
            TimeSpan.FromMinutes(_options.ChallengeTtlMinutes),
            ct);

        return ServiceResult<PasskeyRegistrationOptionsDto>.Success(result.Options);
    }
}

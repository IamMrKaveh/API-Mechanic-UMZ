using Application.Passkey.Contracts;
using Application.Passkey.Features.Shared;
using Application.Passkey.Options;
using Application.Security.Contracts;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Passkey.Features.Commands.BeginPasskeyLogin;

public sealed record BeginPasskeyLoginCommand : ICommand<PasskeyLoginOptionsDto>;

public sealed class BeginPasskeyLoginHandler(
    IPasskeyChallengeStore challengeStore,
    IPasskeyService passkeyService,
    IRateLimitService rateLimitService,
    ICurrentUserService currentUser,
    IFeatureManager featureManager,
    IOptions<PasskeyOptions> options)
    : ICommandHandler<BeginPasskeyLoginCommand, PasskeyLoginOptionsDto>
{
    private readonly PasskeyOptions _options = options.Value;

    public async Task<ServiceResult<PasskeyLoginOptionsDto>> Handle(
        BeginPasskeyLoginCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AdminPasskey))
            return ServiceResult<PasskeyLoginOptionsDto>.Failure("ورود ادمین با کلید دسترسی غیرفعال است.");

        var ip = currentUser.IpAddress ?? "unknown";
        var limit = await rateLimitService.IsLimitedAsync(
            $"passkey:login:begin:{ip}",
            _options.LoginRateLimitAttempts,
            _options.LoginRateLimitWindowMinutes);
        if (limit.IsLimited)
            return ServiceResult<PasskeyLoginOptionsDto>.RateLimitExceeded(
                "تعداد تلاش‌های ورود با کلید دسترسی بیش از حد مجاز است. لطفاً بعداً تلاش کنید.");

        var flowId = Guid.NewGuid().ToString("N");
        var result = passkeyService.CreateAssertionOptions(flowId, []);

        await challengeStore.StoreAsync(
            $"passkey:login:{flowId}",
            result.SerializedOptions,
            TimeSpan.FromMinutes(_options.ChallengeTtlMinutes),
            ct);

        return ServiceResult<PasskeyLoginOptionsDto>.Success(result.Options);
    }
}

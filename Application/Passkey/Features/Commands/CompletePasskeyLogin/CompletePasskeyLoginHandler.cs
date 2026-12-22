using Application.Auth.Features.Shared;
using Application.Passkey.Contracts;
using Application.Passkey.Features.Shared;
using Application.Passkey.Options;
using Application.Security.Contracts;
using Application.User.Features.Shared;
using Domain.Security.Interfaces;
using Domain.Security.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.ValueObjects;

namespace Application.Passkey.Features.Commands.CompletePasskeyLogin;

public sealed record CompletePasskeyLoginCommand(
    string FlowId,
    PasskeyAssertionResponseDto Response) : ICommand<AuthResult>;

public sealed class CompletePasskeyLoginValidator : AbstractValidator<CompletePasskeyLoginCommand>
{
    public CompletePasskeyLoginValidator()
    {
        RuleFor(x => x.FlowId)
            .NotEmpty().WithMessage("شناسه جریان ورود با کلید دسترسی الزامی است.")
            .MaximumLength(64).WithMessage("شناسه جریان ورود با کلید دسترسی نامعتبر است.");

        RuleFor(x => x.Response).NotNull().WithMessage("پاسخ کلید دسترسی الزامی است.");
        RuleFor(x => x.Response.Id).NotEmpty().WithMessage("شناسه کلید دسترسی الزامی است.");
        RuleFor(x => x.Response.RawId).NotEmpty().WithMessage("شناسه خام کلید دسترسی الزامی است.");
        RuleFor(x => x.Response.ClientDataJson).NotEmpty().WithMessage("داده کلاینت کلید دسترسی الزامی است.");
        RuleFor(x => x.Response.AuthenticatorData).NotEmpty().WithMessage("داده احراز هویت کلید دسترسی الزامی است.");
        RuleFor(x => x.Response.Signature).NotEmpty().WithMessage("امضای کلید دسترسی الزامی است.");
    }
}

public sealed class CompletePasskeyLoginHandler(
    IAdminPasskeyCredentialRepository credentialRepository,
    IPasskeyChallengeStore challengeStore,
    IPasskeyService passkeyService,
    IUserRepository userRepository,
    ISessionService sessionService,
    IJwtTokenGenerator jwtTokenGenerator,
    IRateLimitService rateLimitService,
    ICurrentUserService currentUser,
    IAuditService auditService,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IOptions<PasskeyOptions> options,
    IOptions<JwtOptions> jwtOptions,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CompletePasskeyLoginCommand, AuthResult>
{
    private const string UniformError = "ورود با کلید دسترسی ناموفق بود.";

    private readonly PasskeyOptions _options = options.Value;
    private readonly JwtOptions _jwtOptions = jwtOptions.Value;

    public async Task<ServiceResult<AuthResult>> Handle(
        CompletePasskeyLoginCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AdminPasskey))
            return ServiceResult<AuthResult>.Failure("ورود ادمین با کلید دسترسی غیرفعال است.");

        var rawIp = currentUser.IpAddress;
        var ipAddress = string.IsNullOrWhiteSpace(rawIp)
            ? IpAddress.Unknown
            : IpAddress.Create(rawIp);

        var limit = await rateLimitService.IsLimitedAsync(
            $"passkey:login:complete:{rawIp ?? "unknown"}",
            _options.LoginRateLimitAttempts,
            _options.LoginRateLimitWindowMinutes);
        if (limit.IsLimited)
            return ServiceResult<AuthResult>.RateLimitExceeded(
                "تعداد تلاش‌های ورود با کلید دسترسی بیش از حد مجاز است. لطفاً بعداً تلاش کنید.");

        var optionsJson = await challengeStore.ConsumeAsync($"passkey:login:{request.FlowId}", ct);
        if (string.IsNullOrWhiteSpace(optionsJson))
            return ServiceResult<AuthResult>.Failure("چالش ورود منقضی یا نامعتبر است.");

        var credential = await credentialRepository.GetByCredentialIdAsync(request.Response.Id, ct);
        if (credential is null)
            return ServiceResult<AuthResult>.Failure(UniformError);

        var user = await userRepository.GetByIdAsync(credential.UserId, ct);
        if (user is null || !user.IsActive || !user.IsAdmin)
            return ServiceResult<AuthResult>.Failure(UniformError);

        if (user.IsLockedOut)
            return ServiceResult<AuthResult>.Forbidden(
                "حساب کاربری به دلیل تلاش‌های ناموفق متعدد قفل شده است. لطفاً بعداً تلاش کنید.");

        var verification = await passkeyService.VerifyAssertionAsync(
            optionsJson,
            request.Response,
            credential.PublicKey,
            credential.SignCount,
            credential.UserId.Value,
            ct);

        if (!verification.Success)
        {
            if (verification.SignCountDecreased)
            {
                await auditService.LogSecurityEventAsync(
                    "PasskeySignCountDecreased",
                    "کاهش شمارنده امضای کلید دسترسی ادمین شناسایی شد.",
                    ipAddress,
                    user.Id,
                    ct);
            }

            return ServiceResult<AuthResult>.Failure(UniformError);
        }

        var now = dateTimeProvider.UtcNow;
        credential.RecordSuccessfulAssertion(verification.SignCount, now);
        credentialRepository.Update(credential);

        user.RecordSuccessfulLogin();
        userRepository.Update(user);

        var deviceDescriptor = !string.IsNullOrWhiteSpace(currentUser.UserAgent)
            ? currentUser.UserAgent
            : "Passkey";

        var sessionResult = await sessionService.CreateSessionAsync(
            user.Id,
            ipAddress,
            deviceDescriptor,
            ct);
        if (sessionResult.IsSuccess is false)
            return ServiceResult<AuthResult>.Failure(sessionResult.Error);

        await unitOfWork.SaveChangesAsync(ct);

        var refreshSession = sessionResult.Value!;
        var sessionId = SessionId.From(refreshSession.SessionId);
        var accessToken = jwtTokenGenerator.GenerateAccessToken(user, sessionId);

        return ServiceResult<AuthResult>.Success(new AuthResult
        {
            AccessToken = accessToken,
            RefreshToken = refreshSession.RefreshToken,
            AccessTokenExpiresAt = now.AddMinutes(_jwtOptions.AccessTokenExpirationMinutes),
            RefreshTokenExpiresAt = refreshSession.ExpiresAt,
            User = user.Adapt<UserProfileDto>(),
            IsNewUser = false
        });
    }
}

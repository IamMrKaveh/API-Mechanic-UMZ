using Application.Auth.Features.Shared;
using Application.User.Features.Shared;
using Domain.Security.Interfaces;
using Domain.Security.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Auth.Features.Commands.VerifyOtp;

public class VerifyOtpHandler(
    IOtpRepository otpRepository,
    IUserRepository userRepository,
    ISessionService sessionService,
    IJwtTokenGenerator jwtTokenGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    IOptions<JwtOptions> jwtOptions,
    IOptions<AuthOptions> authOptions,
    IAdminPasskeyCredentialRepository passkeyRepository,
    IFeatureManager featureManager)
    : ICommandHandler<VerifyOtpCommand, AuthResult>
{
    private readonly JwtOptions _jwtOptions = jwtOptions.Value;
    private readonly AuthOptions _authOptions = authOptions.Value;

    public async Task<ServiceResult<AuthResult>> Handle(
        VerifyOtpCommand request,
        CancellationToken ct)
    {
        var phoneNumber = PhoneNumber.Create(request.PhoneNumber);

        var rawIp = currentUser.IpAddress;
        var ipAddress = string.IsNullOrWhiteSpace(rawIp)
            ? IpAddress.Unknown
            : IpAddress.Create(rawIp);

        var otpCode = OtpCode.Create(request.Code);

        var user = await userRepository.GetByPhoneNumberAsync(phoneNumber, ct);

        if (user is null)
            return ServiceResult<AuthResult>.Failure("کاربری با این شماره یافت نشد.");

        // Locked-out accounts cannot attempt verification at all.
        if (user.IsLockedOut)
            return ServiceResult<AuthResult>.Forbidden(
                "حساب کاربری به دلیل تلاش‌های ناموفق متعدد قفل شده است. لطفاً بعداً تلاش کنید.");

        var otp = await otpRepository.GetLatestActiveByUserIdAsync(user.Id, request.Purpose, ct);

        if (otp is null)
            return ServiceResult<AuthResult>.Failure("کد OTP فعالی یافت نشد.");

        var now = dateTimeProvider.UtcNow;
        try
        {
            otp.Verify(otpCode, now);
        }
        catch (DomainException ex)
        {
            otpRepository.Update(otp);
            user.RecordFailedLogin(
                _authOptions.MaxFailedLoginAttempts,
                TimeSpan.FromMinutes(_authOptions.LockoutDurationMinutes));
            userRepository.Update(user);
            return ServiceResult<AuthResult>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        otpRepository.Update(otp);

        // Successful verification clears the failed-attempt counter.
        user.RecordSuccessfulLogin();
        userRepository.Update(user);

        if (user.IsAdmin
            && await featureManager.IsEnabledAsync(FeatureFlags.AdminPasskey)
            && await featureManager.IsEnabledAsync(FeatureFlags.AdminPasskeyRequired)
            && await passkeyRepository.CountByUserIdAsync(user.Id, ct) > 0)
            return ServiceResult<AuthResult>.Forbidden(
                "ورود ادمین با کلید دسترسی (Passkey) الزامی است.");

        var deviceDescriptor = !string.IsNullOrWhiteSpace(request.DeviceInfo)
            ? request.DeviceInfo
            : currentUser.UserAgent;

        var sessionResult = await sessionService.CreateSessionAsync(
            user.Id,
            ipAddress,
            deviceDescriptor,
            ct);

        if (sessionResult.IsSuccess is false)
            return ServiceResult<AuthResult>.Failure(sessionResult.Error);

        var refreshSession = sessionResult.Value!;
        var newSessionId = SessionId.From(refreshSession.SessionId);
        var jwtAccessToken = jwtTokenGenerator.GenerateAccessToken(user, newSessionId);
        var userDto = user.Adapt<UserProfileDto>();

        return ServiceResult<AuthResult>.Success(new AuthResult
        {
            AccessToken = jwtAccessToken,
            RefreshToken = refreshSession.RefreshToken,
            AccessTokenExpiresAt = dateTimeProvider.UtcNow.AddMinutes(_jwtOptions.AccessTokenExpirationMinutes),
            RefreshTokenExpiresAt = refreshSession.ExpiresAt,
            User = userDto,
            IsNewUser = string.IsNullOrWhiteSpace(user.FullName.FirstName)
                        && string.IsNullOrWhiteSpace(user.FullName.LastName)
        });
    }
}

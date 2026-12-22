using Application.Auth.Features.Shared;
using Application.Referral.Contracts;
using Domain.Security.Aggregates;
using Domain.Security.Interfaces;
using Domain.Security.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Auth.Features.Commands.SendOtp;

public class SendOtpHandler(
    IUnitOfWork unitOfWork,
    IPostCommitActions postCommitActions,
    IOtpService otpService,
    IOtpRepository otpRepository,
    IUserRepository userRepository,
    IInitialAdminOptions initialAdminOptions,
    IDateTimeProvider dateTimeProvider,
    IOptions<AuthOptions> authOptions,
    IReferralService? referralService = null)
    : ICommandHandler<SendOtpCommand>
{
    public async Task<ServiceResult> Handle(SendOtpCommand request, CancellationToken ct)
    {
        var phoneNumber = PhoneNumber.Create(request.PhoneNumber);

        var user = await userRepository.GetByPhoneNumberAsync(phoneNumber, ct);
        var isNewUser = false;
        if (user is null)
        {
            isNewUser = true;
            // SEC-24 (design decision, documented): registration is phone-first -
            // verifying an OTP for an unknown number creates the account. The
            // response is identical to the existing-user path, so number
            // enumeration is not possible; the trade-off is that any valid
            // number can self-provision an account.
            user = Domain.User.Aggregates.User.RegisterByPhone(phoneNumber);

            if (IsInitialAdmin(phoneNumber.Value))
            {
                user.PromoteToAdmin();
            }

            await userRepository.AddAsync(user, ct);
        }

        if (isNewUser && referralService is not null && !string.IsNullOrWhiteSpace(request.ReferralCode))
            await referralService.TryRegisterAsync(request.ReferralCode, user.Id, ct);

        var rateLimitOk = await otpService.ValidateRateLimitAsync(user.Id, request.Purpose, ct);
        if (!rateLimitOk)
            return ServiceResult.Failure("تعداد درخواست OTP بیش از حد مجاز است. لطفاً بعداً تلاش کنید.");

        // OTP length and expiration come from the Auth section (single source of
        // truth) so configured security behavior matches what actually happens.
        var options = authOptions.Value;
        var otpCode = string.IsNullOrWhiteSpace(options.TestOtpCode)
            ? OtpCode.Generate(options.OtpLength)
            : OtpCode.Create(options.TestOtpCode);
        var now = dateTimeProvider.UtcNow;
        var otp = UserOtp.Create(user.Id, otpCode, request.Purpose, TimeSpan.FromMinutes(options.OtpExpirationMinutes), now);
        await otpRepository.AddAsync(otp, ct);

        postCommitActions.Enqueue(async token =>
        {
            var sendResult = await otpService.SendOtpAsync(phoneNumber, otpCode, request.Purpose, token);
            return sendResult.IsFailure
                ? ServiceResult.Failure(sendResult.Error)
                : ServiceResult.Success();
        });

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }

    private bool IsInitialAdmin(string phoneNumberValue)
    {
        if (initialAdminOptions.PhoneNumbers.Count == 0)
            return false;

        foreach (var configured in initialAdminOptions.PhoneNumbers)
        {
            if (string.IsNullOrWhiteSpace(configured))
                continue;

            if (string.Equals(configured.Trim(), phoneNumberValue, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
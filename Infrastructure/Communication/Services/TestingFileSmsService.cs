using Application.Communication.Contracts;
using Domain.Security.ValueObjects;
using Domain.User.ValueObjects;

namespace Infrastructure.Communication.Services;

public sealed class TestingFileSmsService : ISmsService
{
    public Task<bool> SendOtpSMSAsync(
        PhoneNumber phoneNumber,
        OtpCode code,
        CancellationToken ct = default)
    {
        var directory = Environment.GetEnvironmentVariable("E2E_OTP_DIR")
            ?? Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "e2e", "otp");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, $"{phoneNumber.Value}.txt"), code.Value);
        return Task.FromResult(true);
    }

    public Task<bool> SendSmsAsync(
        PhoneNumber phoneNumber,
        string message,
        CancellationToken ct = default)
    {
        var directory = Environment.GetEnvironmentVariable("E2E_SMS_DIR")
            ?? Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "e2e", "sms");
        Directory.CreateDirectory(directory);
        File.WriteAllText(
            Path.Combine(directory, $"{phoneNumber.Value}-{DateTime.UtcNow:yyyyMMddHHmmssfff}.txt"),
            message);
        return Task.FromResult(true);
    }
}

using Domain.Security.ValueObjects;
using Domain.User.ValueObjects;
using Infrastructure.Communication.Services;

namespace Tests.Infrastructure.Communication.Services;

public class TestingFileSmsServiceTests
{
    [Fact]
    public async Task SendOtpSMSAsync_WritesCodeToPhoneFileUnderConfiguredDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ledka-otp-" + Guid.NewGuid().ToString("N"));
        var previous = Environment.GetEnvironmentVariable("E2E_OTP_DIR");
        Environment.SetEnvironmentVariable("E2E_OTP_DIR", directory);
        try
        {
            var sut = new TestingFileSmsService();

            var result = await sut.SendOtpSMSAsync(
                PhoneNumber.Create("09120000001"),
                OtpCode.Create("123456"),
                CancellationToken.None);

            result.ShouldBeTrue();
            File.ReadAllText(Path.Combine(directory, "09120000001.txt")).ShouldBe("123456");
        }
        finally
        {
            Environment.SetEnvironmentVariable("E2E_OTP_DIR", previous);
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}

using Application.Notification.Contracts;

namespace Infrastructure.Communication.Services;

public sealed class TestingFileEmailService : IEmailService
{
    public Task<bool> SendEmailAsync(
        string to,
        string subject,
        string body,
        CancellationToken ct = default)
    {
        var directory = Environment.GetEnvironmentVariable("E2E_EMAIL_DIR")
            ?? Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "e2e", "email");
        Directory.CreateDirectory(directory);

        var safeName = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(to)))[..16];
        var file = Path.Combine(directory, $"{safeName}-{DateTime.UtcNow:yyyyMMddHHmmssfff}.txt");
        File.WriteAllText(file, $"To: {to}{Environment.NewLine}Subject: {subject}{Environment.NewLine}{Environment.NewLine}{body}");
        return Task.FromResult(true);
    }
}

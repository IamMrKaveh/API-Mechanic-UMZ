using System.Security.Cryptography;
using System.Text;

namespace Application.Risk.Services;

public static class RiskSignalHasher
{
    public static string? HashIp(string? ipAddress) => Hash(ipAddress);

    public static string? HashUserAgent(string? userAgent) => Hash(userAgent);

    public static string? Hash(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var normalized = value.Trim().ToLowerInvariant();
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));

        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

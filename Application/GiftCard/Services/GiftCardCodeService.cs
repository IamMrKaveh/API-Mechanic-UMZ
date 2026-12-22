using System.Security.Cryptography;
using System.Text;
using Application.GiftCard.Options;
using Microsoft.Extensions.Options;

namespace Application.GiftCard.Services;

public sealed class GiftCardCodeService(IOptions<GiftCardOptions> options)
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 16;

    public string Generate()
    {
        Span<char> chars = stackalloc char[CodeLength];
        for (var i = 0; i < CodeLength; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];

        var raw = new string(chars);
        return $"{raw[..4]}-{raw[4..8]}-{raw[8..12]}-{raw[12..16]}";
    }

    public static string Normalize(string? code)
        => new string((code ?? string.Empty).Where(c => c != '-' && !char.IsWhiteSpace(c)).ToArray())
            .Trim()
            .ToUpperInvariant();

    public static bool IsValidFormat(string? code)
    {
        var normalized = Normalize(code);
        return normalized.Length == CodeLength && normalized.All(c => Alphabet.Contains(c));
    }

    public string Hash(string rawCode)
    {
        var normalized = Normalize(rawCode);
        var key = Encoding.UTF8.GetBytes(options.Value.HmacKey);
        var hash = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

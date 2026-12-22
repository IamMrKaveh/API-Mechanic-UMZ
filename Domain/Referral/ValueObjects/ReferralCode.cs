using System.Security.Cryptography;

namespace Domain.Referral.ValueObjects;

public sealed class ReferralCode : ValueObject
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const int Length = 8;

    public string Value { get; }

    private ReferralCode(string value) => Value = value;

    public static ReferralCode Generate()
    {
        Span<char> buffer = stackalloc char[Length];
        for (var i = 0; i < Length; i++)
            buffer[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new ReferralCode(new string(buffer));
    }

    public static ReferralCode Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("کد ارجاع الزامی است.");

        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length != Length || normalized.Any(c => !Alphabet.Contains(c)))
            throw new DomainException("کد ارجاع نامعتبر است.");

        return new ReferralCode(normalized);
    }

    public static bool TryNormalize(string? value, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var candidate = value.Trim().ToUpperInvariant();
        if (candidate.Length != Length || candidate.Any(c => !Alphabet.Contains(c))) return false;
        normalized = candidate;
        return true;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}

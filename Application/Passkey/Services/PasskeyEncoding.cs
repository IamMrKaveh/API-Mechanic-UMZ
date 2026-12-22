namespace Application.Passkey.Services;

public static class PasskeyEncoding
{
    public static string Encode(byte[] bytes)
        => Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static byte[] Decode(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new FormatException("مقدار Base64Url خالی است.");

        var normalized = value.Trim().Replace('-', '+').Replace('_', '/');
        var remainder = normalized.Length % 4;
        if (remainder == 1)
            throw new FormatException("مقدار Base64Url نامعتبر است.");
        if (remainder == 2)
            normalized += "==";
        else if (remainder == 3)
            normalized += "=";

        return Convert.FromBase64String(normalized);
    }

    public static string EncodeUserId(Guid userId) => Encode(userId.ToByteArray());
}

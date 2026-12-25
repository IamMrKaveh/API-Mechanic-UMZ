namespace Application.Vendor.Features.Shared;

public static class VendorRowVersion
{
    public static bool TryParse(string? value, out byte[]? bytes)
    {
        bytes = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;

        try
        {
            bytes = Convert.FromBase64String(value.Trim());
            return bytes.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static bool IsValidBase64(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        Span<byte> buffer = stackalloc byte[value.Length];
        return Convert.TryFromBase64String(value.Trim(), buffer, out var written) && written > 0;
    }
}

namespace Presentation.Vendor.Endpoints;

public static class VendorHttp
{
    public const string IfMatchHeader = "If-Match";

    public static string? StripIfMatch(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
            return trimmed[1..^1];

        return trimmed;
    }

    public static void WriteETag(HttpResponse response, string? rowVersion)
    {
        if (!string.IsNullOrWhiteSpace(rowVersion))
            response.Headers["ETag"] = $"\"{rowVersion}\"";
    }
}

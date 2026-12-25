using System.Text.RegularExpressions;

namespace Application.Assistant.Services;

public static partial class AssistantDataMasker
{
    public const string PhonePlaceholder = "[REDACTED_PHONE]";
    public const string AddressPlaceholder = "[REDACTED_ADDRESS]";

    [GeneratedRegex(@"(?<!\d)(?:\+?98|0)?9\d{9}(?!\d)")]
    private static partial Regex MobilePhoneRegex();

    [GeneratedRegex(@"(?<!\d)0\d{2,3}\d{7,8}(?!\d)")]
    private static partial Regex LandlineRegex();

    [GeneratedRegex(@"(?:آدرس|نشانی|address)\s*[:：]?\s*[^\n\r]+", RegexOptions.IgnoreCase)]
    private static partial Regex AddressLabelRegex();

    [GeneratedRegex(@"(?:خیابان|کوچه|بلوار|میدان|پلاک|واحد|طبقه|street|avenue|building|unit)\s+[^\n\r,،؛;]+", RegexOptions.IgnoreCase)]
    private static partial Regex AddressClauseRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex HtmlTagRegex();

    public static string Mask(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var masked = MobilePhoneRegex().Replace(text, PhonePlaceholder);
        masked = LandlineRegex().Replace(masked, PhonePlaceholder);
        masked = AddressLabelRegex().Replace(masked, AddressPlaceholder);
        masked = AddressClauseRegex().Replace(masked, AddressPlaceholder);

        return masked;
    }

    public static string StripHtml(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        return HtmlTagRegex().Replace(text, " ");
    }

    public static string ToUntrustedContext(string? text)
    {
        var cleaned = StripHtml(text).Replace("<", "‹").Replace(">", "›");
        return Mask(cleaned);
    }
}

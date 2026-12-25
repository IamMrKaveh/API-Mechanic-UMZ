namespace Application.Assistant.Services;

public static class AssistantTicketClassifier
{
    private static readonly string[] UrgentKeywords =
        ["فوری", "اضطراری", "urgent", "critical", "asap"];

    private static readonly string[] HighKeywords =
        ["شکایت", "تاخیر", "تأخیر", "ناموفق", "مشکل", "خطا", "کلاهبرداری", "complaint", "failed"];

    private static readonly string[] BillingKeywords =
        ["پرداخت", "فاکتور", "مالی", "کیف پول", "بازگشت وجه", "استرداد", "billing", "payment", "invoice", "refund"];

    private static readonly string[] TechnicalKeywords =
        ["ورود", "رمز", "حساب", "فنی", "باگ", "خطای سیستم", "technical", "login", "password", "error", "bug"];

    private static readonly string[] OrderKeywords =
        ["سفارش", "مرسوله", "ارسال", "تحویل", "order", "shipment", "delivery", "tracking"];

    public static string SuggestCategory(string? text)
    {
        var value = text ?? string.Empty;

        if (ContainsAny(value, BillingKeywords))
            return "Billing";

        if (ContainsAny(value, TechnicalKeywords))
            return "Technical";

        if (ContainsAny(value, OrderKeywords))
            return "Order";

        return "General";
    }

    public static string SuggestPriority(string? text)
    {
        var value = text ?? string.Empty;

        if (ContainsAny(value, UrgentKeywords))
            return "Urgent";

        if (ContainsAny(value, HighKeywords))
            return "High";

        return "Normal";
    }

    private static bool ContainsAny(string text, string[] keywords)
        => keywords.Any(keyword => text.Contains(keyword, StringComparison.OrdinalIgnoreCase));
}

using System.Text.RegularExpressions;

namespace Application.Assistant.Services;

public enum AssistantIntentKind
{
    None = 0,
    MyOrders = 1,
    OrderStatus = 2,
    ProductSearch = 3
}

public sealed record AssistantIntent(
    AssistantIntentKind Kind,
    string Query,
    string? OrderIdentifier = null);

public static partial class AssistantIntentResolver
{
    [GeneratedRegex(@"(?:ORD-\d{8}-[A-Z0-9]{4,12}|[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})")]
    private static partial Regex OrderIdentifierRegex();

    [GeneratedRegex(@"(?:سفارش(?:‌|\s)?(?:های|ها|ات)?\s*من|سفارشات\s*من|آخرین\s*سفارش(?:‌|\s)?(?:های)?\s*من|my\s+orders?|list\s+(?:my\s+)?orders?)", RegexOptions.IgnoreCase)]
    private static partial Regex MyOrdersRegex();

    [GeneratedRegex(@"(?:وضعیت\s*سفارش|پیگیری\s*سفارش|سفارشم\s*کجاست|order\s+status|track\s+(?:my\s+)?order)", RegexOptions.IgnoreCase)]
    private static partial Regex OrderStatusRegex();

    [GeneratedRegex(@"(?:جستجو|جست‌وجو|قیمت|خرید|search|product|price)", RegexOptions.IgnoreCase)]
    private static partial Regex ProductSearchRegex();

    public static AssistantIntent Resolve(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return new AssistantIntent(AssistantIntentKind.None, string.Empty);

        var trimmed = message.Trim();
        var orderIdentifier = OrderIdentifierRegex().Match(trimmed);
        var identifier = orderIdentifier.Success ? orderIdentifier.Value : null;

        if (OrderStatusRegex().IsMatch(trimmed))
            return new AssistantIntent(AssistantIntentKind.OrderStatus, trimmed, identifier);

        if (identifier is not null && trimmed.Contains("سفارش", StringComparison.Ordinal))
            return new AssistantIntent(AssistantIntentKind.OrderStatus, trimmed, identifier);

        if (MyOrdersRegex().IsMatch(trimmed))
            return new AssistantIntent(AssistantIntentKind.MyOrders, trimmed);

        if (ProductSearchRegex().IsMatch(trimmed))
            return new AssistantIntent(AssistantIntentKind.ProductSearch, trimmed);

        return new AssistantIntent(AssistantIntentKind.None, trimmed);
    }
}

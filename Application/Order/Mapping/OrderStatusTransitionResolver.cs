using Domain.Order.ValueObjects;

namespace Application.Order.Mapping;

/// <summary>
/// The direct admin status transitions accepted by
/// <c>UpdateOrderStatusHandler</c>. This is the single source of truth for
/// the admin UI: every transition listed here is domain-allowed and handled
/// by the handler's switch (Pending/Processing/Shipped/Delivered/Returned/
/// Refunded targets); transitions handled elsewhere (cancel, expire,
/// payment callbacks marking Paid) are intentionally not offered here.
/// </summary>
public static class OrderStatusTransitionResolver
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> AllowedAdminTransitions =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Paid"] = ["Processing", "Refunded"],
            ["Processing"] = ["Shipped"],
            ["Shipped"] = ["Delivered", "Returned"],
            ["Created"] = ["Pending"],
            ["Reserved"] = ["Pending"],
            ["Pending"] = [],
            ["Failed"] = ["Pending"],
            ["Delivered"] = ["Returned", "Refunded"],
            ["Cancelled"] = [],
            ["Returned"] = ["Refunded"],
            ["Refunded"] = [],
            ["Expired"] = []
        };

    public static IReadOnlyList<string> GetAllowedTransitions(OrderStatusValue status)
    {
        if (status is null)
            return [];

        return AllowedAdminTransitions.TryGetValue(status.Value, out var transitions)
            ? transitions
            : [];
    }
}
using Application.Cart.Options;
using Domain.Cart.Aggregates;
using Domain.Cart.Enum;

namespace Application.Cart.Services;

public enum CartRecoveryAction
{
    None = 0,
    SendNotification = 1,
    SendSms = 2,
    IssueDiscount = 3,
    Cancel = 4
}

public static class CartRecoveryDecisionService
{
    public static CartRecoveryAction DecideNextAction(
        CartRecoveryJourney journey,
        Domain.Cart.Aggregates.Cart cart,
        DateTime now,
        CartRecoveryOptions options)
    {
        ArgumentNullException.ThrowIfNull(journey);
        ArgumentNullException.ThrowIfNull(cart);
        ArgumentNullException.ThrowIfNull(options);

        if (journey.Status != CartRecoveryJourneyStatus.Active)
            return CartRecoveryAction.None;

        if (cart.IsCheckedOut || cart.IsEmpty)
            return CartRecoveryAction.Cancel;

        var lastActivity = cart.UpdatedAt ?? cart.CreatedAt;

        if (!journey.NotifiedAt.HasValue
            && now >= lastActivity.AddMinutes(options.NotificationDelayMinutes))
            return CartRecoveryAction.SendNotification;

        if (!journey.SmsSentAt.HasValue
            && !journey.SmsSkippedAt.HasValue
            && journey.NotifiedAt.HasValue
            && now >= lastActivity.AddMinutes(options.SmsDelayMinutes))
            return CartRecoveryAction.SendSms;

        if (!journey.DiscountIssuedAt.HasValue
            && now >= lastActivity.AddMinutes(options.DiscountDelayMinutes))
            return CartRecoveryAction.IssueDiscount;

        return CartRecoveryAction.None;
    }

    public static bool IsEligible(
        Domain.Cart.Aggregates.Cart? cart,
        bool hasActiveOrder,
        bool hasJourneyWithinCap,
        DateTime now,
        CartRecoveryOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (cart is null || cart.UserId is null || cart.IsCheckedOut || cart.IsEmpty)
            return false;

        if (hasActiveOrder || hasJourneyWithinCap)
            return false;

        var lastActivity = cart.UpdatedAt ?? cart.CreatedAt;
        return now >= lastActivity.AddMinutes(options.NotificationDelayMinutes);
    }
}

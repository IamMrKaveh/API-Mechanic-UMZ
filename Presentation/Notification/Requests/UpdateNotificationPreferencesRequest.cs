namespace Presentation.Notification.Requests;

public record UpdateNotificationPreferencesRequest(
    IReadOnlyCollection<string> DisabledTypeNames,
    bool? SmsConsent = null,
    bool? EmailConsent = null,
    bool? WebPushConsent = null);

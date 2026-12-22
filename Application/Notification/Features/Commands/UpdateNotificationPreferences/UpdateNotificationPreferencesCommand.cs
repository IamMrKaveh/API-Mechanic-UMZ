namespace Application.Notification.Features.Commands.UpdateNotificationPreferences;

public sealed record UpdateNotificationPreferencesCommand(
    IReadOnlyCollection<string> DisabledTypeNames,
    bool? SmsConsent = null,
    bool? EmailConsent = null,
    bool? WebPushConsent = null) : ICommand<Unit>, IAuditableCommand
{
    public string AuditEventType => "Notification";

    public string AuditAction => "UpdateNotificationPreferences";

    public string? AuditEntityType => "User";

    public string? AuditEntityId => null;
}

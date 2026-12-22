using Application.Notification.Contracts;
using Domain.Notification.Interfaces;
using Domain.Notification.ValueObjects;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;

namespace Infrastructure.Notification.Services;

public sealed class NotificationService(
    INotificationRepository notificationRepository,
    INotificationPreferenceRepository preferenceRepository,
    IAuditService auditService,
    IUnitOfWork unitOfWork) : INotificationService
{
    public async Task CreateNotificationAsync(
        UserId userId,
        string title,
        string message,
        string typeName,
        string? actionUrl = null,
        Guid? referenceId = null,
        string? referenceType = null,
        CancellationToken ct = default)
    {
        var notificationType = NotificationType.FromString(typeName);

        if (!await IsEnabledAsync(userId, notificationType, ct))
        {
            await auditService.LogSystemEventAsync(
                "NotificationSuppressed",
                $"Notification '{typeName}' was not created for user {userId.Value} because the user disabled it.",
                ct);
            return;
        }

        var notification = Domain.Notification.Aggregates.Notification.Create(
            NotificationId.NewId(),
            userId,
            notificationType,
            title,
            message,
            actionUrl,
            referenceType,
            referenceId);

        await notificationRepository.AddAsync(notification, ct);

        await unitOfWork.SaveChangesAsync(ct);

        await auditService.LogSystemEventAsync(
            "NotificationCreated",
            $"Notification '{typeName}' created for user {userId.Value}", ct);
    }

    /// <summary>
    /// A user without a preference record receives everything, so the lookup
    /// only matters for the accounts that actually switched something off.
    /// </summary>
    private async Task<bool> IsEnabledAsync(
        UserId userId,
        NotificationType notificationType,
        CancellationToken ct)
    {
        var preference = await preferenceRepository.GetByUserIdAsync(userId, ct);

        return preference is null || preference.IsEnabled(notificationType);
    }

    public async Task MarkAsReadAsync(
        NotificationId notificationId,
        UserId userId,
        CancellationToken ct = default)
    {
        var notification = await notificationRepository.GetByIdAsync(notificationId, ct);
        if (notification is null) return;

        notification.EnsureUserAccess(userId);
        notification.MarkAsRead();
        notificationRepository.Update(notification);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task MarkAllAsReadAsync(
        UserId userId,
        CancellationToken ct = default)
    {
        var unread = await notificationRepository.GetUnreadByUserIdAsync(userId, ct);
        foreach (var n in unread)
            n.MarkAsRead();

        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(
        NotificationId notificationId,
        UserId userId,
        CancellationToken ct = default)
    {
        var notification = await notificationRepository.GetByIdAsync(notificationId, ct);
        if (notification is null) return;

        notification.EnsureUserAccess(userId);
        notificationRepository.Remove(notification);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<bool> IsChannelEnabledAsync(
        UserId userId,
        NotificationChannel channel,
        CancellationToken ct = default)
    {
        var preference = await preferenceRepository.GetByUserIdAsync(userId, ct);

        return channel switch
        {
            NotificationChannel.Email => preference?.EmailConsent ?? true,
            NotificationChannel.Sms => preference?.SmsConsent ?? false,
            NotificationChannel.WebPush => preference?.WebPushConsent ?? true,
            _ => true
        };
    }

    public async Task SendOrderStatusNotificationAsync(
        UserId userId,
        OrderId orderId,
        string oldStatusName,
        string newStatusName,
        CancellationToken ct = default)
    {
        var typeName = newStatusName switch
        {
            "Paid" => "OrderPaid",
            "Shipped" => "OrderShipped",
            "Delivered" => "OrderDelivered",
            "Cancelled" => "OrderCancelled",
            _ => "OrderCreated"
        };

        await CreateNotificationAsync(
            userId,
            "وضعیت سفارش تغییر کرد",
            $"وضعیت سفارش از '{oldStatusName}' به '{newStatusName}' تغییر یافت.",
            typeName,
            $"/dashboard/orders/{orderId.Value}",
            orderId.Value,
            "Order",
            ct);
    }
}
using Application.Notification.Contracts;
using Application.Push.Contracts;
using Domain.Notification.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using Domain.Notification.ValueObjects;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;

namespace Infrastructure.Notification.Services;

public sealed class NotificationService(
    INotificationRepository notificationRepository,
    INotificationPreferenceRepository preferenceRepository,
    IAuditService auditService,
    IUnitOfWork unitOfWork,
    IWebPushSender? webPushSender = null,
    IPushSubscriptionRepository? pushSubscriptionRepository = null,
    IFeatureManager? featureManager = null) : INotificationService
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
        await TrySendWebPushAsync(userId, notificationType, title, message, actionUrl, ct);

        await auditService.LogSystemEventAsync(
            "NotificationCreated",
            $"Notification '{typeName}' created for user {userId.Value}", ct);
    }

    private async Task TrySendWebPushAsync(
        UserId userId,
        NotificationType notificationType,
        string title,
        string message,
        string? actionUrl,
        CancellationToken ct)
    {
        if (webPushSender is null || pushSubscriptionRepository is null || featureManager is null)
            return;
        if (!await featureManager.IsEnabledAsync(FeatureFlags.WebPush))
            return;
        if (!await IsEnabledAsync(userId, notificationType, ct))
            return;
        if (!await IsChannelEnabledAsync(userId, NotificationChannel.WebPush, ct))
            return;

        var subscriptions = await pushSubscriptionRepository.ListByUserIdAsync(userId, ct);
        foreach (var subscription in subscriptions)
        {
            var status = await webPushSender.SendAsync(
                subscription, new WebPushPayload(title, message, actionUrl), ct);
            if (status == WebPushSendStatus.Expired)
            {
                pushSubscriptionRepository.Remove(subscription);
            }
            else if (status == WebPushSendStatus.Delivered)
            {
                subscription.MarkSuccess(DateTime.UtcNow);
                pushSubscriptionRepository.Update(subscription);
            }
        }

        if (subscriptions.Count > 0)
            await unitOfWork.SaveChangesAsync(ct);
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
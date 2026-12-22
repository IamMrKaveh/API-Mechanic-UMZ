using System.Net;
using Application.Push.Contracts;
using Application.Push.Options;
using PushSubscriptionEntity = Domain.Notification.Aggregates.PushSubscription;
using Microsoft.Extensions.Options;
using WebPush;

namespace Infrastructure.Push.Services;

public sealed class WebPushSender(
    IOptions<VapidOptions> options,
    IAuditService auditService,
    ILogger<WebPushSender> logger) : IWebPushSender
{
    public async Task<WebPushSendStatus> SendAsync(
        PushSubscriptionEntity subscription,
        WebPushPayload payload,
        CancellationToken ct = default)
    {
        var vapid = options.Value;
        if (string.IsNullOrWhiteSpace(vapid.PublicKey) || string.IsNullOrWhiteSpace(vapid.PrivateKey))
            return WebPushSendStatus.Failed;

        try
        {
            var client = new WebPushClient();
            var details = new VapidDetails(vapid.Subject, vapid.PublicKey, vapid.PrivateKey);
            var target = new WebPush.PushSubscription(subscription.Endpoint, subscription.P256dh, subscription.Auth);
            var body = System.Text.Json.JsonSerializer.Serialize(new
            {
                title = payload.Title,
                body = payload.Body,
                url = payload.Url
            });

            await client.SendNotificationAsync(target, body, details, ct);
            return WebPushSendStatus.Delivered;
        }
        catch (WebPushException ex) when (ex.StatusCode == HttpStatusCode.NotFound || ex.StatusCode == HttpStatusCode.Gone)
        {
            return WebPushSendStatus.Expired;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Web push delivery failed for subscription {SubscriptionId}", subscription.Id.Value);
            await auditService.LogWarningAsync(
                $"WebPushDeliveryFailed: subscription {subscription.Id.Value} ({ex.GetType().Name})", ct);
            return WebPushSendStatus.Failed;
        }
    }
}

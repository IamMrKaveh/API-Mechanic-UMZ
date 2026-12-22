using Domain.Notification.Aggregates;

namespace Application.Push.Contracts;

public enum WebPushSendStatus
{
    Delivered = 1,
    Expired = 2,
    Failed = 3
}

public sealed record WebPushPayload(string Title, string Body, string? Url);

public interface IWebPushSender
{
    Task<WebPushSendStatus> SendAsync(PushSubscription subscription, WebPushPayload payload, CancellationToken ct = default);
}

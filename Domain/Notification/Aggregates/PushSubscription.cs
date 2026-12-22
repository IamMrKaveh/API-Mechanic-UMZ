using Domain.Notification.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.Notification.Aggregates;

public sealed class PushSubscription : AggregateRoot<PushSubscriptionId>
{
    private PushSubscription()
    { }

    public UserId UserId { get; private set; } = default!;
    public string Endpoint { get; private set; } = string.Empty;
    public string P256dh { get; private set; } = string.Empty;
    public string Auth { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public DateTime? LastSuccessAt { get; private set; }

    public static PushSubscription Create(UserId userId, string endpoint, string p256dh, string auth, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(endpoint) || endpoint.Length > 2048)
            throw new DomainException("نشانی اشتراک اعلان نامعتبر است.");
        if (string.IsNullOrWhiteSpace(p256dh) || string.IsNullOrWhiteSpace(auth))
            throw new DomainException("کلیدهای اشتراک اعلان الزامی است.");

        return new PushSubscription
        {
            Id = PushSubscriptionId.NewId(),
            UserId = userId,
            Endpoint = endpoint.Trim(),
            P256dh = p256dh.Trim(),
            Auth = auth.Trim(),
            CreatedAt = now
        };
    }

    public void RefreshKeys(string p256dh, string auth)
    {
        if (string.IsNullOrWhiteSpace(p256dh) || string.IsNullOrWhiteSpace(auth))
            throw new DomainException("کلیدهای اشتراک اعلان الزامی است.");
        P256dh = p256dh.Trim();
        Auth = auth.Trim();
    }

    public void Reassign(UserId userId) => UserId = userId;

    public void MarkSuccess(DateTime now) => LastSuccessAt = now;
}

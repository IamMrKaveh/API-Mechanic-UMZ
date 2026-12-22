using Domain.Notification.Aggregates;
using Domain.User.ValueObjects;

namespace Domain.Notification.Interfaces;

public interface IPushSubscriptionRepository
{
    Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken ct = default);

    Task<IReadOnlyList<PushSubscription>> ListByUserIdAsync(UserId userId, CancellationToken ct = default);

    Task AddAsync(PushSubscription subscription, CancellationToken ct = default);

    void Update(PushSubscription subscription);

    void Remove(PushSubscription subscription);
}

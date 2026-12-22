using Domain.Notification.Aggregates;
using Domain.Notification.Interfaces;
using Domain.User.ValueObjects;

namespace Infrastructure.Push.Repositories;

public sealed class PushSubscriptionRepository(DBContext context) : IPushSubscriptionRepository
{
    public Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken ct = default)
        => context.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == endpoint, ct);

    public async Task<IReadOnlyList<PushSubscription>> ListByUserIdAsync(UserId userId, CancellationToken ct = default)
        => await context.PushSubscriptions.Where(s => s.UserId == userId).ToListAsync(ct);

    public async Task AddAsync(PushSubscription subscription, CancellationToken ct = default)
        => await context.PushSubscriptions.AddAsync(subscription, ct);

    public void Update(PushSubscription subscription) => context.PushSubscriptions.Update(subscription);

    public void Remove(PushSubscription subscription) => context.PushSubscriptions.Remove(subscription);
}

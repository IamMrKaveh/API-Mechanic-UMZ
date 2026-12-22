using Application.Cache.Contracts;
using Application.Passkey.Contracts;

namespace Infrastructure.Passkey.Services;

public sealed class PasskeyChallengeStore(ICacheService cacheService) : IPasskeyChallengeStore
{
    public Task StoreAsync(
        string key,
        string payload,
        TimeSpan ttl,
        CancellationToken ct = default)
        => cacheService.SetAsync(key, payload, ttl, ct);

    public Task<string?> ConsumeAsync(string key, CancellationToken ct = default)
        => cacheService.GetAndRemoveAsync<string>(key, ct);
}

namespace Application.Passkey.Contracts;

public interface IPasskeyChallengeStore
{
    Task StoreAsync(
        string key,
        string payload,
        TimeSpan ttl,
        CancellationToken ct = default);

    Task<string?> ConsumeAsync(string key, CancellationToken ct = default);
}

using IDatabase = StackExchange.Redis.IDatabase;

namespace Infrastructure.Cache.Redis.Services;

public sealed class RedisCacheService(
    IConnectionMultiplexer redis,
    IOptions<CacheOptions> options,
    ILogger<RedisCacheService> logger) : ICacheService
{
    private readonly IDatabase _db = redis.GetDatabase();
    private readonly CacheOptions _options = options.Value;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private string PrefixKey(string key) => $"{_options.KeyPrefix}:{key}";

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        try
        {
            var value = await _db.StringGetAsync(PrefixKey(key));
            if (!value.HasValue) return default;
            return JsonSerializer.Deserialize<T>((string)value!, SerializerOptions);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cache get failed for key {Key}", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default)
    {
        try
        {
            var serialized = JsonSerializer.Serialize(value, SerializerOptions);
            var exp = expiry ?? TimeSpan.FromMinutes(_options.DefaultExpirationMinutes);
            await _db.StringSetAsync(PrefixKey(key), serialized, exp);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cache set failed for key {Key}", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        try
        {
            await _db.KeyDeleteAsync(PrefixKey(key));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cache remove failed for key {Key}", key);
        }
    }

    public async Task<T?> GetAndRemoveAsync<T>(string key, CancellationToken ct = default)
    {
        try
        {
            var value = await _db.StringGetDeleteAsync(PrefixKey(key));
            if (!value.HasValue) return default;
            return JsonSerializer.Deserialize<T>((string)value!, SerializerOptions);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cache get-and-remove failed for key {Key}", key);
            return default;
        }
    }


    public async Task<bool> ExistsAsync(string key, CancellationToken ct = default)
    {
        try
        {
            return await _db.KeyExistsAsync(PrefixKey(key));
        }
        catch
        {
            return false;
        }
    }
}

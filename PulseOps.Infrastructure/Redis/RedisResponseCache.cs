using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace PulseOps.Infrastructure.Redis;

public sealed class RedisResponseCache
{
    private readonly RedisConnection _connection;
    private readonly ILogger<RedisResponseCache> _logger;

    public RedisResponseCache(RedisConnection connection, ILogger<RedisResponseCache> logger)
    {
        _connection = connection;
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        try
        {
            var value = await _connection.Database.StringGetAsync(key);
            return value.IsNullOrEmpty ? default : JsonSerializer.Deserialize<T>((string)value!);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis response cache read failed for {CacheKey}", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl)
    {
        try
        {
            await _connection.Database.StringSetAsync(key, JsonSerializer.Serialize(value), ttl);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis response cache write failed for {CacheKey}", key);
        }
    }

    public async Task RemoveAsync(string key)
    {
        try
        {
            await _connection.Database.KeyDeleteAsync(key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis response cache invalidation failed for {CacheKey}", key);
        }
    }
}

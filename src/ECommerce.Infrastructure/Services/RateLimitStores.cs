using ECommerce.Core.Entities;
using ECommerce.Core.Interfaces;
using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace ECommerce.Infrastructure.Services;

/// <summary>
/// Fixed-window counters in the application's database. Shared by every instance that uses the same
/// database, with no extra infrastructure. This is the default store.
/// </summary>
public class DbRateLimitStore : IRateLimitStore
{
    private readonly ECommerceDbContext _db;

    public DbRateLimitStore(ECommerceDbContext db) => _db = db;

    public async Task<long> IncrementAsync(string key, long windowStart)
    {
        var updated = await _db.RateLimitCounters.Where(c => c.Key == key && c.WindowStart == windowStart)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Count, c => c.Count + 1));
        if (updated == 0)
        {
            _db.RateLimitCounters.Add(new RateLimitCounter { Key = key, WindowStart = windowStart, Count = 1 });
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Another instance created the row first: count this request on that row instead.
                _db.ChangeTracker.Clear();
                await _db.RateLimitCounters.Where(c => c.Key == key && c.WindowStart == windowStart)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.Count, c => c.Count + 1));
            }
        }
        return await _db.RateLimitCounters.AsNoTracking().Where(c => c.Key == key && c.WindowStart == windowStart)
            .Select(c => (long)c.Count).FirstOrDefaultAsync();
    }

    public Task PruneAsync(long olderThanWindow) =>
        _db.RateLimitCounters.Where(c => c.WindowStart < olderThanWindow).ExecuteDeleteAsync();
}

/// <summary>
/// Fixed-window counters in Redis (INCR with a key expiry), for deployments that already run Redis and
/// want the limit shared across instances with separate databases. Selected with RateLimit:Store = "Redis"
/// plus RateLimit:RedisConnection. Unit-tested against a fake IDatabase; not run against a real Redis here.
/// </summary>
public class RedisRateLimitStore : IRateLimitStore
{
    internal const string Script = """
        local count = redis.call('INCR', KEYS[1])
        if count == 1 then redis.call('EXPIRE', KEYS[1], ARGV[1]) end
        return count
        """;

    private readonly IDatabase _db;
    private readonly int _windowSeconds;

    public RedisRateLimitStore(IDatabase db, int windowSeconds)
    {
        _db = db;
        _windowSeconds = Math.Max(1, windowSeconds);
    }

    public async Task<long> IncrementAsync(string key, long windowStart)
    {
        var result = await _db.ScriptEvaluateAsync(Script,
            new RedisKey[] { $"ratelimit:{key}:{windowStart}" },
            new RedisValue[] { _windowSeconds * 3 });
        return (long)result;
    }

    public Task PruneAsync(long olderThanWindow) => Task.CompletedTask; // keys expire on their own
}

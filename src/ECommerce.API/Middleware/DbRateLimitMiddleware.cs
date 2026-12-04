using ECommerce.Core.Interfaces;

namespace ECommerce.API.Middleware;

/// <summary>
/// Fixed-window rate limit for /api/auth/*. The counters live behind IRateLimitStore: the database store
/// (default, shared by every instance that uses the same database) or a Redis store (RateLimit:Store = "Redis").
/// Excess requests get HTTP 429.
/// </summary>
public class DbRateLimitMiddleware
{
    private readonly RequestDelegate _next;
    private readonly int _limit;
    private readonly int _windowSeconds;

    public DbRateLimitMiddleware(RequestDelegate next, IConfiguration config)
    {
        _next = next;
        _limit = config.GetValue("RateLimit:AuthPermitLimit", 10);
        _windowSeconds = Math.Max(1, config.GetValue("RateLimit:AuthWindowSeconds", 60));
    }

    public async Task InvokeAsync(HttpContext context, IRateLimitStore store)
    {
        if (!context.Request.Path.StartsWithSegments("/api/auth"))
        {
            await _next(context);
            return;
        }

        var key = "auth:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        var window = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / _windowSeconds;

        var count = await store.IncrementAsync(key, window);
        await store.PruneAsync(window - 5);
        if (count > _limit)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = _windowSeconds.ToString();
            await context.Response.WriteAsJsonAsync(new { status = 429, detail = "Too many requests. Try again later." });
            return;
        }

        await _next(context);
    }
}

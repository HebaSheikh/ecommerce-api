using ECommerce.Core.Entities;
using ECommerce.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.API.Middleware;

/// <summary>
/// Fixed-window rate limit for /api/auth/* kept in the database, so several API instances that share one
/// database share the same counters (no Redis or other paid infrastructure needed). Excess requests get HTTP 429.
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

    public async Task InvokeAsync(HttpContext context, ECommerceDbContext db)
    {
        if (!context.Request.Path.StartsWithSegments("/api/auth"))
        {
            await _next(context);
            return;
        }

        var key = "auth:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        var window = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / _windowSeconds;

        var updated = await db.RateLimitCounters.Where(c => c.Key == key && c.WindowStart == window)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Count, c => c.Count + 1));
        if (updated == 0)
        {
            db.RateLimitCounters.Add(new RateLimitCounter { Key = key, WindowStart = window, Count = 1 });
            try
            {
                await db.SaveChangesAsync();
                await db.RateLimitCounters.Where(c => c.WindowStart < window - 5).ExecuteDeleteAsync();
            }
            catch (DbUpdateException)
            {
                // Another instance created the row first: count this request on that row instead.
                db.ChangeTracker.Clear();
                await db.RateLimitCounters.Where(c => c.Key == key && c.WindowStart == window)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.Count, c => c.Count + 1));
            }
        }

        var count = await db.RateLimitCounters.AsNoTracking().Where(c => c.Key == key && c.WindowStart == window)
            .Select(c => c.Count).FirstOrDefaultAsync();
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

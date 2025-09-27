using Ayla.GatewayHost.Services;
using StackExchange.Redis;

namespace Ayla.GatewayHost.Middleware;

public class RateLimitMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx, PolicyEngine pe, IConnectionMultiplexer mux)
    {
        var routeId = ctx.GetRouteId(); var consumerId = ctx.GetConsumerId();
        if (routeId is null || consumerId is null) { await next(ctx); return; }

        var eff = await pe.For(ctx, routeId.Value, consumerId.Value, ctx.RequestAborted);
        if (!eff.RateLimit) { await next(ctx); return; }

        var key = $"rl:{consumerId}:{routeId}:{DateTime.UtcNow:yyyyMMddHHmm}";
        var (ok, remaining) = await RedisScripts.TryConsumeAsync(mux, key, eff.Burst, eff.PerMinute, ctx.RequestAborted);
        ctx.Response.Headers["X-RateLimit-Remaining"] = remaining.ToString("F0");

        if (!ok)
        {
            ctx.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            ctx.Response.Headers["Retry-After"] = "1";
            await ctx.Response.WriteAsJsonAsync(new { error = "rate_limited" });
            return;
        }

        await next(ctx);
    }
}
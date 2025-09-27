using System.Text.Json;

using Ayla.Gateway.Data;
using Ayla.GatewayHost.Services;

using Microsoft.EntityFrameworkCore;

using StackExchange.Redis;

namespace Ayla.GatewayHost.Middleware;

public class IdempotencyMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx, GatewayDbContext db, PolicyEngine pe, IConnectionMultiplexer mux)
    {
        if (ctx.Request.Method is not ("POST" or "PUT" or "PATCH"))
        { await next(ctx); return; }

        var key = ctx.Request.Headers["Idempotency-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(key))
        { await next(ctx); return; }

        var routeId = ctx.GetRouteId(); var consumerId = ctx.GetConsumerId();
        if (routeId is null || consumerId is null) { await next(ctx); return; }
        var eff = await pe.For(ctx, routeId.Value, consumerId.Value, ctx.RequestAborted);
        if (!eff.Idempotency) { await next(ctx); return; }

        var redis = mux.GetDatabase();
        var redisKey = $"idem:{consumerId}:{key}";
        var cached = await redis.StringGetAsync(redisKey);
        if (cached.HasValue)
        {
            var rec = JsonSerializer.Deserialize<CachedResponse>(cached!)!;
            ctx.Response.StatusCode = rec.StatusCode;
            if (rec.Headers is not null)
                foreach (var (h, v) in rec.Headers) ctx.Response.Headers[h] = v;
            await ctx.Response.Body.WriteAsync(rec.Body ?? []);
            return;
        }

        var originalBody = ctx.Response.Body;
        await using var mem = new MemoryStream();
        ctx.Response.Body = mem;

        await next(ctx);

        mem.Position = 0;
        var copy = mem.Length <= 1_000_000 ? await ReadAll(mem) : Array.Empty<byte>();
        mem.Position = 0;
        await mem.CopyToAsync(originalBody);
        ctx.Response.Body = originalBody;

        var toCache = new CachedResponse
        {
            StatusCode = ctx.Response.StatusCode,
            Headers = ctx.Response.Headers.ToDictionary(h => h.Key, h => h.Value.ToString()),
            Body = copy
        };
        var payload = JsonSerializer.SerializeToUtf8Bytes(toCache);
        await redis.StringSetAsync(redisKey, payload, TimeSpan.FromHours(24));
    }

    static async Task<byte[]> ReadAll(Stream s) { using var ms = new MemoryStream(); await s.CopyToAsync(ms); return ms.ToArray(); }

    record CachedResponse
    {
        public int StatusCode { get; set; }
        public Dictionary<string, string>? Headers { get; set; }
        public byte[]? Body { get; set; }
    }
}

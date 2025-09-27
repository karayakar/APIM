using System.Security.Cryptography;
using System.Text;
using Ayla.Gateway.Data;
using Microsoft.EntityFrameworkCore;

namespace Ayla.GatewayHost.Middleware;

public class ApiKeyAuthMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx, GatewayDbContext db)
    {
        var apiKey = ctx.Request.Headers["X-API-Key"].FirstOrDefault()
                  ?? ctx.Request.Query["api_key"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { error = "API key required" });
            return;
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));
        var consumer = await db.Consumers.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ApiKeyHash == hash && c.Enabled);

        if (consumer is null)
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { error = "Invalid API key" });
            return;
        }

        ctx.Items["consumer-id"] = consumer.Id.ToString();
        ctx.Items["tenant-id"] = consumer.TenantId.ToString();

        await next(ctx);
    }
}
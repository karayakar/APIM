using System.Net;
using Ayla.GatewayHost.Services;

namespace Ayla.GatewayHost.Middleware;

public class ClientIpFilterMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx, PolicyEngine policies)
    {
        var routeId = ctx.GetRouteId();
        var consumerId = ctx.GetConsumerId();

        if (routeId is null || consumerId is null)
        { await next(ctx); return; }

        var eff = await policies.For(ctx, routeId.Value, consumerId.Value, ctx.RequestAborted);
        if (!eff.IpFilter) { await next(ctx); return; }

        var remoteIp = ctx.Connection.RemoteIpAddress ?? IPAddress.Loopback;
        var allowed = eff.AllowedCidrs.Length == 0 ||
                      eff.AllowedCidrs.Any(c => IpInCidr(remoteIp, c));

        if (!allowed)
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            await ctx.Response.WriteAsJsonAsync(new { error = "ip_not_allowed" });
            return;
        }

        await next(ctx);
    }

    private static bool IpInCidr(IPAddress ip, string cidr)
    {
        var parts = cidr.Split('/');
        var baseIp = IPAddress.Parse(parts[0]);
        var prefix = int.Parse(parts[1]);

        var ipBytes = ip.GetAddressBytes();
        var baseBytes = baseIp.GetAddressBytes();

        if (ipBytes.Length != baseBytes.Length) return false;
        var bits = prefix;
        for (int b = 0; b < ipBytes.Length; b++)
        {
            byte mask = bits >= 8 ? (byte)255 : bits <= 0 ? (byte)0 : (byte)~(255 >> bits);
            if ((ipBytes[b] & mask) != (baseBytes[b] & mask)) return false;
            bits -= 8;
        }
        return true;
    }
}
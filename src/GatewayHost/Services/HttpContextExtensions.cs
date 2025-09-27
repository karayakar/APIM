namespace Ayla.GatewayHost.Services;

public static class HttpContextExtensions
{
    public static Guid? GetRouteId(this HttpContext ctx)
    {
        if (ctx.Items.TryGetValue("ayla:routeId", out var v) && v is string s && Guid.TryParse(s, out var g)) return g;
        return null;
    }
    public static Guid? GetConsumerId(this HttpContext ctx)
    {
        if (ctx.Items.TryGetValue("consumer-id", out var v) && v is string s && Guid.TryParse(s, out var g)) return g;
        return null;
    }
}
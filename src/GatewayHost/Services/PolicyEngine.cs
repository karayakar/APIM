using Ayla.Gateway.Data;
using Microsoft.EntityFrameworkCore;

namespace Ayla.GatewayHost.Services;

public record EffectivePolicies(
    bool IpFilter, string[] AllowedCidrs,
    bool Idempotency, int IdemBodyLimitBytes,
    bool RateLimit, int PerMinute, int Burst);

public class PolicyEngine
{
    private readonly GatewayDbContext _db;
    public PolicyEngine(GatewayDbContext db) => _db = db;

    public async Task<EffectivePolicies> For(HttpContext ctx, Guid routeId, Guid consumerId, CancellationToken ct)
    {
        var route = await _db.ApiRoutes.AsNoTracking().Include(r => r.Tenant).Include(r => r.Upstream).FirstAsync(r => r.Id == routeId, ct);
        var consumer = await _db.Consumers.AsNoTracking().Include(c => c.Plan).FirstAsync(c => c.Id == consumerId, ct);

        var perMin = route.RequestsPerMinute ?? consumer.Plan?.RequestsPerMinute ?? 120;
        var burst = route.Burst ?? consumer.Plan?.Burst ?? 60;
        var cidrs = (route.AllowedCidrsCsv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return new EffectivePolicies(
            route.EnableIpFilter, cidrs,
            route.EnableIdempotency, 1_000_000,
            route.EnableRateLimit, perMin, burst);
    }
}
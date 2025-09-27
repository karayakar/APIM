using Microsoft.EntityFrameworkCore;

using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Ayla.Gateway.Data;

public static class Seed
{
    public static async Task EnsureSeedAsync(GatewayDbContext db)
    {
        // tablo yoksa zaten Migrate oluşturacak
        await db.Database.EnsureCreatedAsync();

        if (await db.Tenants.AnyAsync()) return;

        var tenantId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var planId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var consId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var upId = Guid.Parse("00000000-0000-0000-0000-0000000000AA");
        var routeId = Guid.Parse("00000000-0000-0000-0000-0000000000BB");

        db.Tenants.Add(new Tenant { Id = tenantId, Name = "demo-tenant", Enabled = true });
        db.Plans.Add(new Plan { Id = planId, Name = "basic", RequestsPerMinute = 120, Burst = 60 });

        db.Consumers.Add(new Consumer
        {
            Id = consId,
            TenantId = tenantId,
            Name = "demo-consumer",
            ApiKeyHash = Sha256("dev-123"),
            Enabled = true,
            PlanId = planId
        });

        db.Upstreams.Add(new Upstream
        {
            Id = upId,
            Scheme = "http",
            Host = "localhost",
            Port = 8081,
            PathBase = "",
            ValidateServerCert = true
        });

        db.ApiRoutes.Add(new ApiRoute
        {
            Id = routeId,
            TenantId = tenantId,
            Name = "echo-http",
            Protocol = Protocol.Http,
            MatchHost = "localhost",
            MatchPathPrefix = "/",
            ListenPort = 8080,
            RequireHttps = false,
            EnableWebSockets = true,
            EnableIdempotency = true,
            EnableRateLimit = true,
            EnableIpFilter = false,
            UpstreamId = upId,
            RequestsPerMinute = 120,
            Burst = 60
        });

        await db.SaveChangesAsync();
    }

    private static string Sha256(string s)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(s));
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes) sb.Append(b.ToString("X2"));
        return sb.ToString();
    }
}

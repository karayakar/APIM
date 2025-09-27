using Microsoft.EntityFrameworkCore;

namespace Ayla.Gateway.Data;

public class GatewayDbContext : DbContext
{
    public GatewayDbContext(DbContextOptions<GatewayDbContext> options) : base(options) {}

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Consumer> Consumers => Set<Consumer>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<ApiRoute> ApiRoutes => Set<ApiRoute>();
    public DbSet<Upstream> Upstreams => Set<Upstream>();
    public DbSet<IdempotencyRecord> Idempotency => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Tenant>().HasKey(x => x.Id);
        b.Entity<Consumer>().HasKey(x => x.Id);
        b.Entity<Plan>().HasKey(x => x.Id);
        b.Entity<ApiRoute>().HasKey(x => x.Id);
        b.Entity<Upstream>().HasKey(x => x.Id);
        b.Entity<IdempotencyRecord>().HasKey(x => x.Id);

        b.Entity<Tenant>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Consumer>().HasIndex(x => x.ApiKeyHash).IsUnique();
        b.Entity<ApiRoute>().HasIndex(x => new { x.TenantId, x.MatchHost, x.MatchPathPrefix, x.ListenPort });

        // relationships
        b.Entity<Consumer>()
            .HasOne(c => c.Tenant).WithMany(t => t.Consumers).HasForeignKey(c => c.TenantId);
        b.Entity<Consumer>()
            .HasOne(c => c.Plan).WithMany().HasForeignKey(c => c.PlanId);
        b.Entity<ApiRoute>()
            .HasOne(r => r.Tenant).WithMany().HasForeignKey(r => r.TenantId);
        b.Entity<ApiRoute>()
            .HasOne(r => r.Upstream).WithMany().HasForeignKey(r => r.UpstreamId);
    }
}
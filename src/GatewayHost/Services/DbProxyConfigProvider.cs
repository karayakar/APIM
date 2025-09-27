using Ayla.Gateway.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Primitives;

using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Forwarder;

namespace Ayla.GatewayHost.Services;

public sealed class DbProxyConfigProvider : BackgroundService, IProxyConfigProvider
{
    private volatile InMemoryProxyConfig _config = new([], []);
    private readonly IServiceProvider _sp;
    private readonly ILogger<DbProxyConfigProvider> _logger;

    public DbProxyConfigProvider(IServiceProvider sp, ILogger<DbProxyConfigProvider> logger)
    {
        _sp = sp;
        _logger = logger;
    }

    public IProxyConfig GetConfig() => _config;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Reload(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                await Reload(stoppingToken);
            }
            catch (TaskCanceledException) { }
            catch (Exception ex) { _logger.LogError(ex, "Config reload failed"); }
        }
    }

    private async Task Reload(CancellationToken ct)
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();

        var rows = await db.ApiRoutes.Include(r => r.Upstream).ToListAsync(ct);

        var yarpRoutes = new List<RouteConfig>();
        var yarpClusters = new List<ClusterConfig>();

        foreach (var r in rows.Where(x =>
                     x.Protocol is Protocol.Http or Protocol.Https or Protocol.Grpc or Protocol.Grpcs or Protocol.WebSocket))
        {
            var clusterId = $"cluster-{r.Id}";
            yarpClusters.Add(new ClusterConfig
            {
                ClusterId = clusterId,
                Destinations = new Dictionary<string, DestinationConfig>
                {
                    ["d1"] = new()
                    {
                        Address = $"{r.Upstream.Scheme}://{r.Upstream.Host}:{r.Upstream.Port}{r.Upstream.PathBase ?? ""}"
                    }
                },
                HttpRequest = new ForwarderRequestConfig { ActivityTimeout = TimeSpan.FromSeconds(120) },
                Metadata = new Dictionary<string, string?> { ["validateServerCert"] = r.Upstream.ValidateServerCert.ToString() }
            });

            yarpRoutes.Add(new RouteConfig
            {
                RouteId = $"route-{r.Id}",
                ClusterId = clusterId,
                Match = new RouteMatch
                {
                    Hosts = new[] { r.MatchHost },
                    Path = $"{r.MatchPathPrefix.TrimEnd('/')}/{{**catch-all}}"
                },
                Transforms = r.EnableWebSockets
                    ? new[] { new Dictionary<string, string?> { ["RequestHeadersCopy"] = "true" } }
                    : null,
                Metadata = new Dictionary<string, string?>
                {
                    ["ayla:routeId"] = r.Id.ToString(),
                    ["ayla:tenantId"] = r.TenantId.ToString()
                }
            });
        }

        var newConfig = new InMemoryProxyConfig(yarpRoutes, yarpClusters);
        var old = Interlocked.Exchange(ref _config, newConfig);
        old.SignalChange(); // YARP'a "konfig değişti" sinyali
        _logger.LogInformation("YARP config reloaded: {Routes} routes, {Clusters} clusters",
            yarpRoutes.Count, yarpClusters.Count);
    }

    private sealed class InMemoryProxyConfig : IProxyConfig
    {
        private readonly CancellationTokenSource _cts = new();
        public InMemoryProxyConfig(IReadOnlyList<RouteConfig> routes, IReadOnlyList<ClusterConfig> clusters)
        { Routes = routes; Clusters = clusters; }

        public IReadOnlyList<RouteConfig> Routes { get; }
        public IReadOnlyList<ClusterConfig> Clusters { get; }
        public IChangeToken ChangeToken => new CancellationChangeToken(_cts.Token);
        public void SignalChange() => _cts.Cancel();
    }
}

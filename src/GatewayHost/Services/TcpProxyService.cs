using System.Net;
using System.Net.Sockets;
using Ayla.Gateway.Data;
using Microsoft.EntityFrameworkCore;

namespace Ayla.GatewayHost.Services;

public class TcpProxyService(IServiceProvider sp, ILogger<TcpProxyService> log) : BackgroundService
{
    private readonly List<TcpListener> _listeners = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();

        var routes = await db.ApiRoutes.Include(r => r.Upstream)
            .Where(r => r.Protocol == Protocol.Tcp || r.Protocol == Protocol.Tls)
            .ToListAsync(stoppingToken);

        foreach (var r in routes)
        {
            var l = new TcpListener(IPAddress.Any, r.ListenPort);
            l.Start();
            _listeners.Add(l);
            _ = AcceptLoop(l, r.Upstream, stoppingToken);
            log.LogInformation("TCP proxy listening {Port} -> {Upstream}:{Uport}", r.ListenPort, r.Upstream.Host, r.Upstream.Port);
        }
    }

    private async Task AcceptLoop(TcpListener l, Upstream up, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var client = await l.AcceptTcpClientAsync(ct);
            _ = HandleClient(client, up, ct);
        }
    }

    private static async Task HandleClient(TcpClient client, Upstream up, CancellationToken ct)
    {
        using var c = client;
        using var upstream = new TcpClient();
        await upstream.ConnectAsync(up.Host, up.Port, ct);

        using var cs = c.GetStream();
        using var us = upstream.GetStream();

        var t1 = cs.CopyToAsync(us, ct);
        var t2 = us.CopyToAsync(cs, ct);
        await Task.WhenAny(t1, t2);
    }
}
using System.Net.Security;
using System.Security.Authentication;

using Ayla.Gateway.Data;
using Ayla.GatewayHost.Middleware;
using Ayla.GatewayHost.Services;

using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Polly;
using Polly.Contrib.WaitAndRetry;

//using StackExchange.Redis;
using System.Threading.RateLimiting;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Transforms;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Kestrel listeners (HTTP1/2 + TLS)
builder.WebHost.ConfigureKestrel(k =>
{
    k.ListenAnyIP(8080); // HTTP
    k.ListenAnyIP(8443, lo => lo.UseHttps()); // HTTPS (HTTP/1.1 + HTTP/2)
    k.ListenAnyIP(50051, lo =>
    {
        lo.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http2;
        // lo.UseHttps("certs/server.pfx", "password"); // enable for gRPC-S
    });
});

// Infra
//builder.Services.AddDbContext<GatewayDbContext>(o =>
//    o.UseNpgsql(builder.Configuration.GetConnectionString("pgsql")));

var dataDir = Path.Combine(builder.Environment.ContentRootPath, "data");
Directory.CreateDirectory(dataDir); // yoksa oluştur
var sqlitePath = Path.Combine(dataDir, "ayla_apim.db");
var sqliteCstr = $"Data Source={sqlitePath}";

// 2) EF Core - SQLite
builder.Services.AddDbContext<GatewayDbContext>(o =>
    o.UseSqlite(sqliteCstr));

//for prod use PostgreSQL
//builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
//    ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("redis")!));

builder.Services.AddSingleton(sp =>
//Tek node/dev için (en pratik): .NET’in in-memory rate limiter’ını kullan.
//Dağıtık değil; birden çok gateway instance’ında paylaşılamaz.
//Prod use redis
    PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetTokenBucketLimiter(
            partitionKey: ctx.Items["consumer-id"]?.ToString() ?? "anon",
            factory: _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = 60,            // burst
                TokensPerPeriod = 120 / 60,   // per-sec refill
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                QueueLimit = 0,
                AutoReplenishment = true
            })));

builder.Services.AddHealthChecks();

// Polly jittered backoff for upstream calls
var retryDelays = Backoff.DecorrelatedJitterBackoffV2(TimeSpan.FromMilliseconds(200), retryCount: 5);
var retryPolicy = Policy<HttpResponseMessage>
    .Handle<HttpRequestException>()
    .OrResult(r => (int)r.StatusCode is >= 500 or 408 or 429)
    .WaitAndRetryAsync(retryDelays);

// YARP + dynamic provider
builder.Services.AddReverseProxy()
    .LoadFromMemory(Array.Empty<RouteConfig>(), Array.Empty<ClusterConfig>())
    .ConfigureHttpClient((_, handler) =>
    {
        handler.SslOptions = new SslClientAuthenticationOptions
        {
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            RemoteCertificateValidationCallback = (_, __, ___, errors) => errors == SslPolicyErrors.None
        };
    })
    .AddTransforms(builderContext =>
    {
        var routeIdStr = builderContext.Route?.RouteId;

        Guid? routeGuid = null;
        if (!string.IsNullOrEmpty(routeIdStr) &&
            routeIdStr.StartsWith("route-", StringComparison.OrdinalIgnoreCase) &&
            Guid.TryParse(routeIdStr.AsSpan("route-".Length), out var gid))
        {
            routeGuid = gid;
        }
        builderContext.AddRequestTransform(ctx =>
        {
            if (routeGuid.HasValue)
                ctx.HttpContext.Items["ayla:routeId"] = routeGuid.Value.ToString();

            if (ctx.HttpContext.Items.TryGetValue("consumer-id", out var cid) && cid is string s)
                ctx.ProxyRequest.Headers.TryAddWithoutValidation("X-Consumer-Id", s);

            return ValueTask.CompletedTask;
        });
    });

builder.Services.AddSingleton<DbProxyConfigProvider>();
builder.Services.AddSingleton<IProxyConfigProvider>(sp => sp.GetRequiredService<DbProxyConfigProvider>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<DbProxyConfigProvider>());

builder.Services.AddScoped<PolicyEngine>();
builder.Services.AddHostedService<TcpProxyService>();


// Add services to the container
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Ayla Gateway Host",
        Version = "v1",
        Description = "YARP-based API Gateway with policy middlewares"
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();
    db.Database.Migrate();           // Migrations varsa uygular ve dosyayı oluşturur
    // db.Database.EnsureCreated();  // (migrations yoksa geçici çözüm; ikisini bir arada kullanmayın)
}


app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});





// Enable middleware to serve swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "GatewayHost v1");
        c.RoutePrefix = "swagger"; // so UI lives at /swagger
    });
}


// Sample health endpoint (already present in your project)
app.MapHealthChecks("/healthz");


// Minimal info root endpoint
app.MapGet("/", () => Results.Ok(new { ok = true, name = "Ayla.APIM" }))
.WithName("Root")
.WithOpenApi();


app.MapHealthChecks("/healthz");

// Gateway pipeline
app.UseMiddleware<ClientIpFilterMiddleware>();
app.UseMiddleware<ApiKeyAuthMiddleware>();
app.UseMiddleware<IdempotencyMiddleware>();
app.UseMiddleware<RateLimitMiddleware>();

// HTTP/HTTPS/WebSockets/gRPC
app.MapReverseProxy();

// minimal info
app.MapGet("/", () => Results.Ok(new { ok = true, name = "Ayla.APIM" }));

app.Run();

using System.Net;
using System.ComponentModel.DataAnnotations.Schema;
using System.Collections.Generic;
using System;

namespace Ayla.Gateway.Data;

public enum Protocol { Http = 0, Https = 1, Grpc = 2, Grpcs = 3, WebSocket = 4, Tcp = 5, Tls = 6 }

public class Tenant
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public ICollection<Consumer> Consumers { get; set; } = new List<Consumer>();
}

public class Consumer
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public string Name { get; set; } = "";
    public string ApiKeyHash { get; set; } = "";  // store SHA-256 hex (never raw key)
    public bool Enabled { get; set; } = true;
    public Guid? PlanId { get; set; }
    public Plan? Plan { get; set; }
}

public class Plan
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public int RequestsPerMinute { get; set; } = 120;
    public int Burst { get; set; } = 60;
}

public class ApiRoute
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public string Name { get; set; } = "";
    public Protocol Protocol { get; set; }
    public string MatchHost { get; set; } = "localhost";
    public string MatchPathPrefix { get; set; } = "/";
    public int ListenPort { get; set; }
    public bool RequireHttps { get; set; }
    public bool EnableWebSockets { get; set; } = true;
    public bool EnableIdempotency { get; set; } = true;
    public bool EnableRateLimit { get; set; } = true;
    public bool EnableIpFilter { get; set; } = false;
    public string? AllowedCidrsCsv { get; set; }
    public Guid UpstreamId { get; set; }
    public Upstream Upstream { get; set; } = null!;
    public int? RequestsPerMinute { get; set; }
    public int? Burst { get; set; }
}

public class Upstream
{
    public Guid Id { get; set; }
    public string Scheme { get; set; } = "http";   // http/https/grpc/grpcs/tcp/tls
    public string Host { get; set; } = "localhost";
    public int Port { get; set; }
    public string? PathBase { get; set; }
    public bool ValidateServerCert { get; set; } = true;
}

public class IdempotencyRecord
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public string ConsumerId { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public int StatusCode { get; set; }
    public string? ResponseHeadersJson { get; set; }
    public byte[]? ResponseBody { get; set; }
}

# Ayla.APIM (C#/.NET 8, self-hosted API Gateway / APIM)

Compact, database-driven API gateway that supports HTTP/HTTPS/WebSockets/REST/gRPC/gRPC-S at L7 (via **YARP**) and a simple L4 **TCP/TLS passthrough proxy**. 
Policies included: **API key auth, rate limiting (token-bucket), exponential backoff (Polly), idempotency, IP allow-list**. 
Config lives in **PostgreSQL**; counters & idem cache in **Redis**.

## Quick start

```bash
# 1) bring up Postgres + Redis + httpbin (for demo upstream)
docker compose up -d

# 2) restore local dotnet tools (for EF migrations)
dotnet tool restore

# 3) build
dotnet build

# 4) create DB schema (from the Gateway.Data project)
dotnet ef migrations add Init --project src/Gateway.Data --startup-project src/GatewayHost
dotnet ef database update --project src/Gateway.Data --startup-project src/GatewayHost

# 5) seed sample tenant/consumer/route/upstream
psql "host=localhost port=5432 dbname=ayla_apim user=postgres password=postgres" -f scripts/seed.sql

# 6) run gateway
dotnet run --project src/GatewayHost

# (optional) run admin api in another terminal
dotnet run --project src/AdminApi
```

Test request (rate-limit headers, idempotency, etc.) — **API key = `dev-123`**

```bash
# plain GET
curl -i -H "X-API-Key: dev-123" http://localhost:8080/echo/get?x=1

# POST with idempotency (same key will replay cached response)
curl -i -X POST -H "X-API-Key: dev-123" -H "Idempotency-Key: order-42" http://localhost:8080/echo/post -d '{"ok":true}'

# trigger rate-limit quickly (default 120/min, burst 60 in demo)
for i in $(seq 1 70); do curl -s -o /dev/null -w "%{http_code} " -H "X-API-Key: dev-123" http://localhost:8080/echo/get; done
echo
```

### What’s inside
- **GatewayHost**: YARP reverse proxy (HTTP/1.1 + HTTP/2), gRPC, WebSockets; policies via middleware; TCP/TLS passthrough service.
- **Gateway.Data**: EF Core entities and context.
- **AdminApi**: minimal CRUD for routes (extend as needed).

> This is a skeleton intended to be **production-shaped** but minimal. Add JWT/OIDC, mTLS, quotas, analytics, OpenTelemetry exporters, etc., to suit your environment.

## Database model (high level)
- Tenants → Consumers (API keys, Plan)
- Plans (rate defaults)
- ApiRoutes (protocol, match host/path, per-route policy flags/overrides)
- Upstreams (scheme/host/port, TLS validation flags)
- IdempotencyRecord (optional cached downstream response snippet)

## Notes
- **gRPC/gRPC-S**: Served via YARP on HTTP/2 listeners. Configure TLS on 8443/50051 as needed.
- **WebSockets**: Enabled per-route (proxy upgrade is automatic when enabled).
- **TCP/TLS**: L4 passthrough (no termination/inspection). Add more listeners/records for multiple ports.
- **Exponential backoff**: Polly jittered backoff for upstream 5xx/408/429 responses + network errors.
- **Redis**: Token-bucket (LUA) for rate limiting + 24h idempotent response cache.
- **Config reload**: background service polls DB every 30 seconds; swap with LISTEN/NOTIFY for instant reloads.

---

## Repo layout
```
Ayla.APIM/
  docker-compose.yml
  src/
    GatewayHost/
    Gateway.Data/
    AdminApi/
  scripts/
    seed.sql
    requests.http
```

## License
Apache-2.0 (for this template). Ship under your org’s license as you wish.
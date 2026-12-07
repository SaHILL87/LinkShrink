# LinkShrink

LinkShrink is a high-throughput URL-shortening service built on **.NET 10**. Its target architecture runs stateless ASP.NET Core API replicas on Kestrel behind Nginx, uses PostgreSQL as the authoritative store and Redis for rate limiting, shared L2 caching, and click counters, and records click analytics asynchronously through a bounded in-process channel.

- See [DATA_FLOW.md](DATA_FLOW.md) for the target API surface, auth and owner-scoped analytics design, PostgreSQL schema, Redis key space, and end-to-end data flows.
- See [AGENTS.md](AGENTS.md) for the verified checked-in prototype inventory, Clean Architecture boundaries, coding/infrastructure invariants, and testing rules.

---

## Target System Architecture

### Component Overview

```text
+-----------------------+        +-----------------------------------+
|        Clients        | -----> |               Nginx               |
|   Web, mobile, API    |  TLS   | TLS termination, reverse proxy,   |
+-----------------------+        | coarse limit_req on redirects     |
                                 +-----------------------------------+
                                                   |
                                      Plain HTTP (private Docker net)
                                                   v
+-------------------------------------------------------------------------+
|                   ASP.NET Core API (N stateless replicas)               |
|                              on Kestrel                                 |
|                                                                         |
|  +-----------------+  +-----------------+  +------------+  +---------+  |
|  |  Api/Middleware |  | Api/Controllers |  | Application|  | Infra   |  |
|  | ForwardedHdrs,  |  | Auth, Links,    |  | & Domain   |  | Workers,|  |
|  | Error, RateLimit|  | Redirect,       |  | Handlers,  |  | Leases, |  |
|  | & JWT Auth      |  | Analytics,Health|  | Entities   |  | Caches  |  |
|  +-----------------+  +-----------------+  +------------+  +---------+  |
+-------------------------------------------------------------------------+
             |                                                |
             v                                                v
+-------------------------------+          +-------------------------------+
|          PostgreSQL           |          |             Redis             |
| Users, URL mappings,          |          | L2 HybridCache (24h),         |
| durable click_events,         |          | Lua sliding-window limits,    |
| worker ID leases (optional)   |          | atomic click counters         |
+-------------------------------+          +-------------------------------+
```

### Redirect Hot Path

See [DATA_FLOW.md](DATA_FLOW.md) for the full redirect and click-ingest flow:

```text
                     +-------------------------+
                     |         Request         |
                     |    GET /{shortCode}     |
                     +-------------------------+
                                  |
                                  v
+-------------------------------------------------------------------+
| HybridCache lookup (one logical call, built-in stampede protection)|
|                                                                   |
|  +-----------------+   miss   +---------------+   miss  +-------+ |
|  |    L1 memory    | -------> |   L2 Redis    | ------> | Post- | |
|  | 60s per replica |          |  24h shared   |         | greSQL| |
|  |  [In-process]   |          | [Ext. store]  |         | [DB]  | |
|  +-----------------+          +---------------+         +-------+ |
+-------------------------------------------------------------------+
                 |                                      :
                 | active match                         : TryWrite (non-blocking)
                 v                                      v
+---------------------------------+      +--------------------------+
|          302 Redirect           |      |      Click channel       |
| Location: stored normalized URL |      | Bounded Channel<Click>   |
+---------------------------------+      | [In-process -> Worker]   |
                                         +--------------------------+
```

---

## Security & Observability

- **Abuse mitigation:** Add abuse reporting and link-blocking controls before public launch.
- **Observability & log redaction:** Emit structured logs and metrics for endpoint latency/status, rate-limit allow/deny counts and Redis errors, `HybridCache` hit/miss/fallback counts, PostgreSQL errors/retries (`23505`), Snowflake rollbacks/lease health, and click-channel queue depth/drops. **Never log** JWT bearer tokens, signing keys, database passwords, raw client IPs, or sensitive query parameters.

---

## Local Development (Current Skeleton)

**Prerequisites:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet restore .\LinkShrink.csproj
dotnet build .\LinkShrink.csproj
dotnet run --project .\LinkShrink.csproj
dotnet test .\tests\UrlShortener.Tests\UrlShortener.Tests.csproj
```

Default URLs from [Properties/launchSettings.json](Properties/launchSettings.json):
- HTTP profile: `http://localhost:5062`
- HTTPS profile: `https://localhost:7198;http://localhost:5062`

Currently active endpoints verified in [WebApplicationExtensions.cs](Api/Extensions/WebApplicationExtensions.cs), [AuthController.cs](Api/Controllers/v1/AuthController.cs), and [UrlController.cs](Api/Controllers/v1/UrlController.cs):
- `POST /api/v1/auth/register` (public registration backed by PostgreSQL `users` and `PasswordHasher`)
- `POST /api/v1/auth/login` (public login issuing HS256 JWT bearer tokens)
- `GET /api/v1/auth/me` (JWT-authenticated current user lookup)
- `POST /api/v1/urls/shrink` (JWT-authenticated URL shortening persisting `url_mappings` in PostgreSQL via `PostgresShortUrlRepository`)
- `GET /health/live`
- `GET /openapi/v1.json` (Development environment only)

Sample HTTP requests and local defaults live in [LinkShrink.http](LinkShrink.http), [appsettings.json](appsettings.json), [appsettings.Development.json](appsettings.Development.json), and gitignored `Api/Confidential.json` (`ConnectionStrings:PostgreSql` and `App:Jwt:SigningKey`).

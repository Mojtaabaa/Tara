# Phase 3 — progress

| ID | Status | Notes |
|----|--------|--------|
| P3-01 | MVP+ | API key + JWT (jti) + IP CIDR; revoke keys + **RevokedJwts** → `gateway.json` |
| P3-03 | MVP+ | In-memory limiter; **Redis** optional (`Tara:Gateway:RateLimit`) fail-closed |
| P3-05 | MVP+ | CORS + security headers; **traceparent** forwarded upstream |
| P3-07 | MVP | Outbox + logging dispatcher |
| P3-09 | MVP+ | Admin APIs + **Console** `gateway.vue` (tenants, security, traffic, keys, jwt) |
| P3-04 | Partial | Redis client in proxy; queue/quota policies backlog |

## Console

Navigation → **Gateway** (`/gateway`). Admin: edit policies, API keys, JWT revoke, **Publish snapshot**.

## Redis rate limit (P3-04)

```json
"Tara": {
  "Gateway": {
    "RateLimit": {
      "UseRedis": true,
      "RedisConnectionString": "localhost:6379",
      "FailClosedOnRedisError": true
    }
  }
}
```

## JWT revoke

- `POST .../gateway/revoked-jwts` with `{ "jwtId": "<jti>" }`
- Dev token: `POST /api/v1/auth/gateway-dev-token` (Development only)
- After revoke, **publish** so proxy loads `RevokedJwtIds`

## Migrations

- `P3_GatewayFoundation` — tenant FKs on `ApiKeys` / `TrafficPolicies` use **NoAction** (SQL Server cascade path limit)
- `P3_RevokedJwt`
- `dotnet ef database update` on Management API DB after deploy

## Smoke

```powershell
.\scripts\Run-P3GatewaySmoke.ps1
.\scripts\Run-P3GatewayJwtSmoke.ps1
.\scripts\Run-P1PilotGate.ps1 -IncludeP3GatewaySmoke -IncludeP3GatewayJwtSmoke
```

## Backlog

P3-02 OIDC, P3-06 discovery, P3-08 MIRA, P3-10 least latency, tenant filters on all APIs, RabbitMQ/RASA.
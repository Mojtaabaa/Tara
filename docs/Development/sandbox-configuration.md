# Sandbox configuration layout

Runtime settings for production hosts live under repository/install **`sandbox/`**, not inside published binaries.

## Update procedure

1. Stop services (`TARA.Proxy`, Management API).
2. Replace application folders (binaries) with the new build.
3. **Do not** delete or overwrite `sandbox/`.
4. Start services and run smoke tests.

## Applications

| Folder | Service |
|--------|---------|
| `sandbox/TARA.Proxy.Host` | Data plane YARP |
| `sandbox/TARA.Management.API` | Control plane API |

Embedded `appsettings*.json` inside projects are minimal fallbacks for tooling only; hosts load authoritative settings from sandbox via `TARA.Common.Sandbox`.

See HTML guide: `src/TARA.Console/public/guide/tara-technical-guide.html`.

## Production pilot defaults (v0.3+)

Shipped `appsettings.Production.json` files include:

- `Tara:Pilot:SeedDefaults` — creates sample Environment + `proxy-dev-1` on first API start when the database is empty.
- `Tara:DevAuth:Users` — console login (`admin@tara.local` / `Admin123!` pilot only).
- `Tara:DevAuth:Nodes` + proxy `Tara:Node` — shared `ApiKey` for `node-login` (see technical guide `#node-apikey`).

Change all secrets before a real production go-live; set `SeedDefaults` to `false` afterward.

## Analytics history (console charts)

Management API samples live proxy metrics when `Tara:Analytics:ProxyBaseUri` points at the proxy admin/metrics base (sandbox default `http://127.0.0.1:5080`). Rollups are stored in SQL (`ops.AnalyticsRollups`); apply migration **P9** after upgrade.

| Key | Default | Purpose |
|-----|---------|---------|
| `Tara:Analytics:HistoryEnabled` | `true` | Background sampling |
| `Tara:Analytics:HistoryPollSeconds` | `300` | Interval between samples |
| `Tara:Analytics:HistoryRetentionDays` | `14` | Purge older buckets |

Console **Analytics** shows live summary plus history table and charts. Set `ProxyBaseUri` on each API host that should collect history (same proxy URL for all environments in MVP).

## Event integrations (outbox / RabbitMQ)

Publish and other domain events are written to `integrations.Outbox`. `OutboxDispatcherHostedService` delivers them:

- `Tara:Integrations:RabbitMq:Enabled: false` — events are logged only (development-safe).
- `Enabled: true` — publishes JSON to RabbitMQ (`RabbitMqPublisher`); routing key `{RoutingKeyPrefix}.{EventType}` on the configured exchange.

Example (see `sandbox/TARA.Management.API/appsettings.Development.json`):

```json
"Integrations": {
  "RabbitMq": {
    "Enabled": true,
    "HostName": "rabbit.internal",
    "Port": 5672,
    "UserName": "tara",
    "Password": "<secret>",
    "Exchange": "tara.events",
    "ExchangeType": "topic",
    "RoutingKeyPrefix": "tara"
  }
}
```

Admins can check broker reachability and outbox counts in console **Configuration → Event integrations** (`GET /api/v1/integrations/status`).

## OIDC (organizational SSO)

When `Tara:Oidc:Enabled` is `true`, the login page shows organizational SSO; callback URL must be registered on the IdP as `{ManagementApiBase}/api/v1/auth/oidc/callback`. See `tara-technical-guide.html` (auth section).
# P1-12 / P1-13 — Snapshot publish and local LKG

## Publish (Management API, dev)

`POST /api/v1/environments/{envId}/publish/snapshot`

- Builds canonical `ReverseProxy` JSON from DB clusters (or sandbox cluster fallback) and **routes** from `appsettings.Development.json`
- Validates route → cluster references
- Stores row in `config.ConfigurationVersions` and updates `config.EnvironmentStates`
- Writes atomic LKG files under `sandbox/TARA.Proxy.Host/lkg/`:
  - `snapshot.json` — full payload `{ "ReverseProxy": { ... } }`
  - `active.json` — `{ "Version", "Sha256", "File" }`

Dev environment id: `11111111-1111-1111-1111-111111111101`

## Proxy load order (`TARA.Runtime.Configuration`)

1. Valid LKG (checksum matches manifest) → use snapshot
2. Else in **Development** → `appsettings.Development.json`
3. Else empty config; non-dev **readiness** fails without LKG

Corrupt checksum snapshots are rejected; previous in-memory config is kept until a valid publish.

## Evidence

```powershell
$env:TARA_SANDBOX_ROOT = "C:\Projects\Tara\sandbox"
curl -X POST http://localhost:<mgmt-port>/api/v1/environments/11111111-1111-1111-1111-111111111101/publish/snapshot
```

Restart proxy and confirm `GET /` shows sandbox path; routes served from LKG when manifest exists.
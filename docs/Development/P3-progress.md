# Phase 3 — complete

See **`P3-phase-complete.md`** for SRS evidence index and pilot gate.

## Highlights

- Gateway: auth, per-tenant traffic rules, rate + concurrency limits, Redis optional, Console panel
- Integrations: outbox on publish/activate, RabbitMQ stub broker, MIRA allowlist + approval tickets
- Discovery: node-validated destination allowlist API
- Balancing: `EwmaLeastLatency` with latency feedback middleware
- OIDC: opt-in via `Tara:Oidc:Enabled` on Management API

## Smokes

```powershell
.\scripts\Run-P3GatewaySmoke.ps1
.\scripts\Run-P3GatewayJwtSmoke.ps1
.\scripts\Run-P1PilotGate.ps1 -IncludeP3GatewaySmoke -IncludeP3GatewayJwtSmoke
```
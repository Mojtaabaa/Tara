# Post-SRS roadmap (optional)

Phases 0–5 from `02_SRS.md` are implemented at MVP. **P6 ops hardening** — see `P6-progress.md`.

Suggested next investments:

| Theme | Items |
| --- | --- |
| Production sign-off | P1-20 soak 24h, VIP cutover evidence, security walkthrough |
| Hardening | Live RabbitMQ/RASA in production; OIDC per-tenant mapping; per-env proxy analytics |
| Ops | GitOps export for snapshots, maintenance windows UI |
| Quality | k6/NBomber capacity gates in CI |

```powershell
.\scripts\Run-P1PilotGate.ps1 `
  -IncludeSmoke -IncludeP2Smoke -IncludeP3GatewaySmoke -IncludeP3GatewayJwtSmoke `
  -IncludeP4Smoke -IncludeP5Smoke
```
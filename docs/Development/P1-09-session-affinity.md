# P1-09 — Session affinity

- Clusters may set `sessionAffinityEnabled` in API/console; published snapshot adds YARP cookie affinity (`TARA.Affinity`, HttpOnly).
- Dev route: `/lb/affinity/*` → `cluster-lb-affinity`.
- Smoke: `scripts/Run-P1SessionAffinitySmoke.ps1` (sticky `instanceId` across requests with cookie jar).

HA shared affinity keys are a P2 concern (multiple nodes).
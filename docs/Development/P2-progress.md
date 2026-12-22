# Phase 2 — progress

| ID | Status | Notes |
|----|--------|--------|
| P2-02 | Done (MVP) | Node APIs, dev JWT, agent, ACK/ETag — see `P2-02-node-sync.md` |
| P2-04 | Done (MVP) | Readiness unhealthy on drain; heartbeat reports `Degraded` during shutdown |
| P2-01 | Done (lab) | Node registration; `Run-P2HaLabSmoke.ps1` + `P2-01-vip-ha-lab.md` (TC-P2-01 N-1) |
| Runtime health | Done (MVP) | `GET /environments/{envId}/health` — nodes + destination inventory |
| P2-05 | Done (MVP) | Per-destination circuit breaker + cooldown — see `P2-05-06-resilience.md` |
| P2-06 | Done (MVP) | Bounded safe retry (`Tara:SafeRetry`) on 502/503/504 when `Tara.RetryAllowed` |
| Probe reports | Done (MVP) | YARP health via heartbeat → `ops.NodeDestinationHealth` → runtime health API |
| P2 smoke | Done | `scripts/Run-P2ResilienceSmoke.ps1`; pilot gate `-IncludeP2Smoke` |
| Health aggregate | Done (MVP) | Env status merges node sync + destination probe inventory |
| Site update package | Done | `Build-TaraSiteUpdatePackage.ps1` + `Update-TaraSite.ps1` |
| Outlier detection | Done (MVP) | Rolling error-rate / latency window → ejection + `OutlierEjected` health |
| Node mTLS | Done (MVP) | Thumbprint binding + agent client cert — see `P2-node-mtls.md` |
| Install guides (HTML) | Done | قدم‌به‌قدم ساده در `tara-technical-guide.html#install-guide`؛ کاربری + معماری به‌روز |

## فاز ۲ — وضعیت نسبت به SRS (`02_SRS.md`)

| شناسه | اولویت | وضعیت | یادداشت |
| --- | --- | --- | --- |
| P2-01 | P0 | Lab MVP | `Run-P2HaLabSmoke.ps1`؛ VIP/L4 واقعی و ثبت نود production-grade باز |
| P2-02 | P0 | Done (MVP) | API + Agent + publish snapshot |
| P2-03 | P1 | باز | Active-Passive، CLI سوئیچ، runbook |
| P2-04 | P0 | Partial MVP | drain/ready در shutdown؛ rolling upgrade / deadline کامل و rollback خودکار باز |
| P2-05 | P0 | Done (MVP) | circuit per destination + cooldown |
| P2-06 | P1 | Partial MVP | safe retry + outlier؛ idempotency-aware retry و بودجهٔ کامل TC-P2-06 باز |
| P2-07 | P1 | باز | IP hash، consistent hash، weighted least requests |
| P2-08 | P0 | Partial | mTLS MVP؛ backup/restore و chaos تست رسمی باز |

## Next backlog candidates (اجرای بعدی)

1. **mTLS تولید** — thumbprint در DB/کنسول؛ `RequireCertificate`؛ CA سازمانی؛ غیرفعال کردن JWT node-login در Production
2. **P2-04** — rolling upgrade runbook، مهاجرت بدون قطع کامل، rollback snapshot
3. **P2-03** — حالت Active-Passive و ابزار CLI اپراتور
4. **P2-07** — الگوریتم‌های توازن پیشرفته + تست TC-P2-07
5. **P2-08** — backup/restore پیکربندی و گواهی؛ سناریوهای chaos (SQL/API/Node down)
6. **P2-01** — یکپارچه‌سازی VIP واقعی (LB/L4) با مستندات deploy سازمان
7. **فاز ۳ (P3)** — rate limit، API gateway security، outbox/events (پس از بستن شکاف‌های P2)

Pilot: `Run-P1PilotGate.ps1 -IncludeSmoke -IncludeP2Smoke -IncludeP2HaLab -IncludeP2MtlsSmoke`
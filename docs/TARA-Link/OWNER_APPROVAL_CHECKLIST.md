# Owner Approval Checklist - TARA Link 1.0.0-rc.1 Staging Readiness

> Date: 2026-12-28 | Baseline frozen RC.1: commit `7f393f1f8546648069f51827d81fe2def11b534d`; archive SHA-256 `cafc31ba11c141e4dd3ecd7478505ed025c5f864f8cfc823901b6f247467a85b`.
> **No Staging/Production deployment, infrastructure change, Push/Merge/Tag, or external system change will be performed until explicit owner approval is recorded.**

## 1. Decisions / Approvals Requested

| # | Decision / Approval | Options / Recommended | Owner Response | Date |
| --- | --- | --- | --- | --- |
| A-01 | Accept RC.1 Freeze baseline (`1.0.0-rc.1`, commit `7f393f1`, package SHA-256 `cafc31ba...`) | Approve frozen baseline / Reject/Revise | Pending | |
| A-02 | Acknowledge RC.1 known findings: `RC1-TS-01` QR PNG rare scaling/decode defect; `RC1-TS-02` probe timeout test flake; `RC1-TS-03` notification test race; full-suite flake history (`TEST_STABILITY_REPORT.md`) | Option A: approve `1.0.0-rc.2` fixes (QR product fix + test hardening) before Staging execution (Recommended for deterministic CI); Option B: proceed Staging with RC.1 and record/retry flakies | Pending | |
| A-03 | Approve Staging environment preparation and provisioning per `STAGING_ARCHITECTURE.md` / `STAGING_INFRASTRUCTURE_REQUIREMENTS.md` | Approve / Defer / Change topology | Pending | |
| A-04 | Confirm Staging isolation from Production/customer data and no Production secrets sharing | Confirm | Pending | |
| A-05 | Provide/assign named owners for `LINK-OPS-001..011` and `LINK-L4-OPS-001..013` | Names/roles per `OPERATIONAL_ACCEPTANCE_CHECKLIST.md` | Pending | |
| A-06 | Approve Staging deployment window and execution of `STAGING_DEPLOYMENT_RUNBOOK.md` (runbook steps 1-21) | Approve window / Hold | Pending | |
| A-07 | Approve staging infrastructure inputs: servers/CPU/RAM/Disk/IP/SQL/Redis/RabbitMQ/DNS/TLS/IIS/AppPool/service accounts/firewall/trusted proxy/secret manager/backup/log/monitoring (17 items) | Complete `STAGING_INFRASTRUCTURE_REQUIREMENTS.md` table | Pending | |
| A-08 | Approve secret provisioning approach (vault/ACL/injection) and key rotation owners; confirm no secrets in chat/docs/repo | Approve / specify vault paths | Pending | |
| A-09 | Approve performance SLOs in `PROPOSED_SLO.md`: 1000 RPS/node, P95 <=50ms, P99 <=100ms, error <0.1%, 24h soak, 2-node aggregate target; decide 5000 RPS qualification scope | Confirm / revise / defer profiles | Pending | |
| A-10 | Decide global rate limiter: accept per-node global `RequestsPerMinute` limitation (per-consumer quota is DB-serialized) or require Redis distributed limiter design/ADR/implementation (not in RC.1) | Accept per-node / require Redis ADR (future RC) | Pending | |
| A-11 | Approve RASA Sandbox pilot (LINK-L4-OPS-001/009) and provide contract/endpoint/secret-store reference/network access; if unavailable confirm RASA remains disabled/Simulated | Approve pilot / Keep disabled/Pending | Pending | |
| A-12 | Approve RabbitMQ/Redis Staging usage & validation scope (`LINK-L4-OPS-002/003`) and credentials/topology references | Approve / Defer (document impact) | Pending | |
| A-13 | Select enterprise system for Pilot 2 (`LINK-L4-OPS-011`) and confirm no external repo changes; approve scope for JAM/TMS/LMS/RAAVI/CDN designs (future adapter work only with new RC/version/changelog) | Select system / Defer | Pending | |
| A-14 | Approve `LINK-L4-OPS-004..013` engagements incl. external webhook receiver, secret manager, rotation drills, multi-node workers, GeoIP (if enabled), DR drill | Approve scope/owners/windows | Pending | |
| A-15 | Approve independent security review/pen-test (`LINK-OPS-011`) and accessibility audit scope/budget | Approve / Defer (blocks Production) | Pending | |
| A-16 | Approve any future new package/version change for rc.2 (if A-02 Option A): QR renderer fix, probe test, notification test, changelog/version bump | Approve rc.2 scope / hold at rc.1 | Pending | |

## 2. Actions Explicitly Authorized by This Approval (After Signature)

- Provision/configure isolated Staging infrastructure per approved inputs (no Production).
- Execute `STAGING_DEPLOYMENT_RUNBOOK.md` steps in approved window; keep feature flags off until controlled activation; run `STAGING_VALIDATION_PLAN.md`, `PERFORMANCE_QUALIFICATION_PLAN.md`; collect evidence.
- Execute `LINK-OPS-001..011` and `LINK-L4-OPS-001..013` with named owners, stop/rollback per checklist.
- If A-02 Option A approved: implement versioned `1.0.0-rc.2` fixes + changelog via new local commit/branch process and rebuild package; existing rc.1 package remains immutable.

## 3. Actions Still Prohibited Without Separate Specific Approval

- Production deployment or Production data/secrets access.
- Push, Merge, Release Tag, external package registry publish.
- Changes to repositories/environments of JAM/TMS/LMS/RAAVI/CDN/RASA/PRTG or other external systems.
- Destructive database/Git operations, real customer data use, bypassing security controls/certificate validation.
- Marking Pending operational items Completed without real Staging evidence.

## 4. Approval Record

```
Approver (Owner) Name/Role:
Decision (Approve / Approve with conditions / Reject):
Conditions / Required changes (reference A-01..A-16):
Signature / Electronic approval reference:
Date (UTC):
Notes:
```

## 5. Pre-Approval Recommendation

- **Recommended:** Approve `1.0.0-rc.2` focused fix (QR PNG scaling + two test hunks) and then proceed Staging with clean test gate; in parallel approve Staging infrastructure provisioning under isolation/secrets rules.
- If schedule requires immediate Staging on frozen `1.0.0-rc.1`: approve with explicit acceptance of Open Findings `RC1-TS-01..03`, require evidence of any flake retry, avoid QR PNG production reliance at risky sizes until rc.2, and keep all Production gates Pending/Blocked.
- Staging/Production statuses remain: **Staging Not Started/Not Validated; Production Not Ready** until approvals + real evidence.

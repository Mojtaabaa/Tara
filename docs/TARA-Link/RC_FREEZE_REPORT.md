# RC.1 Freeze Report - TARA Link 1.0.0-rc.1

> Date: 2026-12-28
> Freeze scope: `1.0.0-rc.1` accepted as the local Development Complete / Release Candidate baseline for Staging readiness.
> No product feature, L5 scope, source change, package rebuild, Push, Merge, Tag or external change was made during this freeze mission.

## 1. Git Freeze State

| Item | Verified Value |
| --- | --- |
| Repository worktree | `C:\Projects\Tara-link-rc` |
| Branch | `feature/tara-link-release-candidate` |
| Base L4 commit | `12e4981bcc8daeb3d21831c15a59bc45972abab9` |
| Frozen RC.1 commit | `7f393f1f8546648069f51827d81fe2def11b534d` |
| Working tree | Clean (`git status --short` empty before/after freeze checks) |
| RC commits (7) | `a9caafa`, `63fdf65`, `94f8688`, `e7f9091`, `b869136`, `3a9c64c`, `7f393f1` |
| Tags at HEAD | None |
| Push / Merge / Tag / Production / Staging deployment | Not performed |
| Other worktrees | `C:\Projects\Tara` main pre-existing user changes untouched (107 status entries); L2/L3/L4/MVP untouched |

## 2. Package Integrity Verification

Verification command (read-only): `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Test-TaraLinkRcPackage.ps1`

| Check | Expected / Frozen Value | Actual Result |
| --- | --- | --- |
| Archive path | `C:\Projects\Tara-link-rc\artifacts\TARA-Link-RC\tara-link-rc-1.0.0-rc.1.zip` | Present |
| Archive SHA-256 | `cafc31ba11c141e4dd3ecd7478505ed025c5f864f8cfc823901b6f247467a85b` | **Match** (`CAFC31BA...` computed) |
| Archive sidecar | `tara-link-rc-1.0.0-rc.1.zip.sha256` | Present, matches archive hash |
| Archive size | — | 21,902,204 bytes |
| Package directory | `...\TARA-Link-RC\tara-link-rc-1.0.0-rc.1\` | Present; 664 files; 61,196,861 bytes |
| Per-file checksums | `SHA256SUMS.txt` | **663 entries checked, 0 missing/mismatch** |
| Version manifest | `version-manifest.json` | version `1.0.0-rc.1`, commit `7f393f1f8546648069f51827d81fe2def11b534d`, `secretsIncluded=false`, `productionInstalled=false` |
| Package script verifier result | all checks PASS | **PASSED** (12/12 checks incl. contents/templates/secret scan) |

### Package Contents Verified

- `bin/management-api` (90 files incl. `TARA.Management.API.exe`), `bin/proxy-host` (61 files incl. `.exe`), `bin/node-agent` (13 files), `bin/gateway` (16 files) — framework-dependent `net10.0` publishes; **no `appsettings*.json` in any bin folder**.
- `console/` production static distribution; template `console/guide` directory with dev/pilot example credentials omitted.
- `scripts/tara-link-migrations-idempotent.sql` (idempotent EF migration script, 663 checksum entries incl. script).
- `config-templates/`: `management-api.appsettings.template.json`, `proxy-host.appsettings.template.json`, `node-agent.appsettings.template.json`, `feature-flag-reference.md`; templates valid JSON with placeholders only (`<...>` 20 placeholders), no real/dev/pilot credentials.
- `sdk/`: `TARA.Link.Client.1.0.0-rc.1.nupkg` (17,398 bytes), `tara-link-js-1.0.0.tgz` (3,315 bytes); local packages, not published.
- `docs/`: `RELEASE_NOTES.md`, `RELEASE_CANDIDATE_CHECKLIST.md`, `PRODUCTION_DEPLOYMENT_PLAN.md`, `ROLLBACK_PLAN.md`, `DISASTER_RECOVERY_PLAN.md`, `KNOWN_LIMITATIONS.md`, `CONFIGURATION_REFERENCE.md`; `api/management-openapi.v1.json`.
- Secret scan: **no dev/pilot/test credential values** in package text files (the only text matches for the word "test-only" were descriptive warning text in `KNOWN_LIMITATIONS.md`/`RELEASE_NOTES.md`, not credential values); binary/appsettings/guide exclusion checks passed.

## 3. Freeze Policy

- `1.0.0-rc.1` source and deployment package are **frozen as-is**. Do not rebuild/overwrite the package without a version change and changelog.
- The following are recorded for **next RC version (`1.0.0-rc.2`, requires owner approval/version bump + changelog)**; none changed in RC.1:
  1. QR PNG renderer integer-scaling fix for rare data/size decode failures (`RC1-TS-01`, `TEST_STABILITY_REPORT.md`).
  2. Test-harness hardening for loopback probe timeout timing (`RC1-TS-02`) and notification terminal-state polling (`RC1-TS-03`); test-only changes.
- Staging preparation documentation/scripts are additive only and do not alter frozen product binaries/source; deployment is prohibited until owner approval.

## 4. Operational Freeze State

- `LINK-OPS-001..011` remain **Pending** (unchanged; details `MVP_OPERATIONAL_BACKLOG.md`, `OPERATIONAL_ACCEPTANCE_CHECKLIST.md`).
- `LINK-L4-OPS-001..013` remain **Pending** (details `PRODUCT_BACKLOG.md`, `OPERATIONAL_ACCEPTANCE_CHECKLIST.md`).
- No operational item was marked Completed during freeze; no Staging/Production access or deployment occurred.
- Staging readiness artifacts created: `STAGING_ARCHITECTURE.md`, `STAGING_INFRASTRUCTURE_REQUIREMENTS.md`, `STAGING_DEPLOYMENT_RUNBOOK.md`, `STAGING_VALIDATION_PLAN.md`, `PERFORMANCE_QUALIFICATION_PLAN.md`, `PROPOSED_SLO.md`, `OPERATIONAL_ACCEPTANCE_CHECKLIST.md`, `ENTERPRISE_INTEGRATION_PILOT_PLAN.md`, `OWNER_APPROVAL_CHECKLIST.md`, `TEST_STABILITY_REPORT.md`, plus controlled read-only verifier `scripts/Test-TaraLinkRcPackage.ps1`.

## 5. Freeze Recommendation

**RC.1 integrity: Verified / Frozen.** Proceed only to owner review and Staging preparation approval; do not deploy or alter RC.1 until explicit owner authorization. Address Open Findings `RC1-TS-01..03` in a versioned `1.0.0-rc.2` (and record changelog) before or alongside Staging test execution if the owner requires a clean deterministic CI gate.

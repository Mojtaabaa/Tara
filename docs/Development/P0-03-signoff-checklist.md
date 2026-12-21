# TC-P0-03 — Architecture artifacts sign-off

| Field | Value |
|-------|--------|
| Backlog | P0-03 |
| Test case | TC-P0-03 |
| Date | 2025-12-21 (artifact drop) |

## Deliverables

| # | Artifact | Path | Build / review status |
|---|----------|------|------------------------|
| 1 | ADR set (01–10 + PoC) | `docs/ADR/` | Complete for P0 |
| 2 | ERD review | `docs/Development/P0-03-erd-review.md` | Approved for P1 migrations |
| 3 | Health contract | `docs/Development/P0-03-health-contract.md` | Aligned with API contract v0.1 |
| 4 | Threat model | `docs/Security/TARA-Threat-Model.md` | Proposed — stakeholder sign-off |
| 5 | PoC evidence P0-01 | `docs/Development/P0-01-benchmark.md` | Recorded |
| 6 | Protocol tests P0-02 | `docs/Development/P0-02-protocol-tests.md` | Automated + smoke script |

## ADR index

| ID | Title | Status |
|----|--------|--------|
| ADR-01 | YARP reverse proxy | Accepted |
| ADR-02 | Control/Data separation | Accepted |
| ADR-03 | SQL Control Plane only | Accepted |
| ADR-04 | Immutable snapshot + LKG | Accepted |
| ADR-05 | Strict health / 503 | Accepted |
| ADR-06 | Windows Service hosting | Accepted |
| ADR-07 | Async integrations | Accepted (P3 impl) |
| ADR-08 | No non-idempotent retry | Accepted (P2 impl) |
| ADR-09 | Aggregated telemetry | Accepted |
| ADR-10 | AI Control Plane only | Accepted (P5 impl) |
| ADR-P0-01 | YARP vs ARR | Proposed (ARR lab pending) |
| ADR-P0-01-health-strict | YARP health details | See ADR-05 + PoC benchmark |

## Stakeholder sign-off (fill)

| Role | Name | Date | Decision |
|------|------|------|----------|
| Architect | | | ☐ Approved ☐ Waiver |
| Security | | | ☐ Approved ☐ Waiver |
| Product Owner | | | ☐ Approved ☐ Waiver |

## Gate

**P0-04** (performance baseline) may proceed in parallel. **P1-01** (solution skeleton) opens after P0 gate Go/No-Go (TC-P1-20 prerequisites include P0).

## Automated check

```powershell
# ADR files present
Get-ChildItem C:\Projects\Tara\docs\ADR\ADR-*.md | Measure-Object
# Expect >= 10 core ADRs + PoC supplements
```
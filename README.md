# TARA — Traffic Allocation & Routing Architecture

Enterprise HTTP reverse proxy and management platform (.NET 10, YARP, Vue 3, SQL Server).

## Repository status

- **Pilot console/API:** **v0.3.8** — soak/sign-off scripts, server-side SLA webhook, production flag PATCH, import backup wizard, guides v0.3.8
- **Phases:** P0–P6 MVP + ops hardening (`docs/Development/P6-progress.md`)
- **Documentation:** `docs/` · user guide: `src/TARA.Console/public/guide/tara-user-guide.html`
- **Solution:** `TARA.slnx` — `src/DataPlane`, `src/ControlPlane`, `src/Shared`, `tests/`
- **PoC:** `poc/` (Phase 0 YARP validation; kept for regression)
- **Offline packages:** `deployment/Package/Build-TaraSiteInstallPackage.ps1` / `Build-TaraSiteUpdatePackage.ps1` → `artifacts/`

## Build and test

```powershell
dotnet restore TARA.slnx --locked-mode
dotnet build TARA.slnx -c Release
dotnet test TARA.slnx -c Release
```

Details: [docs/Development/P1-01-solution-ci.md](docs/Development/P1-01-solution-ci.md). CI: `.github/workflows/ci.yml`.

**Pilot gate (local):** `.\scripts\Run-P1PilotGate.ps1 -IncludePilotCore` (fast) or `-IncludeFullPilot` · sign-off: `.\scripts\Collect-PilotSignOffEvidence.ps1`

**Branding:** source kit at `E:\Documents\LTMS\MicroServcies\Tara\TARA_Brand_Kit_v1.0` — console uses `src/TARA.Console/public/branding/`. See [docs/Development/branding.md](docs/Development/branding.md).

**Configuration:** edit files under [`sandbox/`](sandbox/README.md) only — preserve this folder when updating binaries. Technical guide (fa-IR HTML): `src/TARA.Console/public/guide/tara-technical-guide.html` · Architecture: `tara-architecture.html` (same folder).

## Quick start (P0 PoC)

See [poc/README.md](poc/README.md).

## Management Console (shell)

See [src/TARA.Console/README.md](src/TARA.Console/README.md). User guide: `src/TARA.Console/public/guide/tara-user-guide.html`.

## Agent workflow

Read [AGENTS.md](AGENTS.md) and `docs/Markdown/07_Agentic_Coding.md` before implementing backlog items.

## Phase 0 artifacts

- Sign-off: [docs/Development/P0-03-signoff-checklist.md](docs/Development/P0-03-signoff-checklist.md)
- P0 gate: [docs/Development/P0-gate-summary.md](docs/Development/P0-gate-summary.md)
- Benchmark: [docs/Development/P0-04-performance-baseline.md](docs/Development/P0-04-performance-baseline.md)
- Security: [docs/Security/TARA-Threat-Model.md](docs/Security/TARA-Threat-Model.md)

## License

See [LICENSE](LICENSE) in the repository root.
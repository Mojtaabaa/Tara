# Changelog

## [Unreleased]

## [0.3.9.1] — 2026-12-26

### Added

- Console UX pass: empty states, locale dates, mobile table scroll, releases/intelligence polish, settings access guard.

## [0.3.9] — 2026-12-26

### Added

- Console field help, cluster/publish UX, RTL pagination tooltips, nodes destination status hints, and expanded HTML guides.
- Management API activity/error logs, routes CRUD, analytics rollups; publish validate/plan scoped to environment clusters; publish API integration tests.

## [0.3.8] — prior

### Added

- **v0.3.4 console/API:** YARP routes CRUD, config import schema v2, OIDC login, analytics history + charts, RabbitMQ outbox publisher, integrations status card, OpenAPI snapshot CI (`management-openapi.v1.json`), site install/update packages.
- P1-07 request limits; P1-08/09 WebSocket, streaming, session affinity; P1-19 destination draining; P1-16 routes console page; P1-phase-complete status doc.
- P1-10 forwarded header sanitization and upstream transforms; P1-19 configuration export/import API and console actions; P1-14 disable semantics tests.
- Site install package builder (`deployment/Package/Build-TaraSiteInstallPackage.ps1`) and offline `Install-TaraSite.ps1`.
- P1-20 pilot gate script, sign-off checklist, and soak run sheet template.
- P1-18 Windows Service installer scripts (`deployment/WindowsService/`) and `P1-18-installer.md`.
- P1-17 OpenTelemetry metrics, correlation IDs, `TARA.Telemetry`.
- P1-15/16 JWT RBAC, audit logging, console i18n/auth, cluster CRUD UI, configuration page.
- P1-12/13 snapshot publish and LKG; P1-04/05/06 balancing and strict health.
- TARA Brand Kit v1.0 integrated into console (logos, favicon, theme colors); doc `docs/Development/branding.md`.
- P1-04 RoundRobin/LeastRequests dev routes and balancing smoke script.
- P1-03 cluster/destination CRUD API, EF config schema migration, validation and route-reference delete guard.
- Sandbox configuration layout (`sandbox/`), `TARA.Common.Sandbox`, technical HTML guide, console links.
- P1-03 domain placeholders for cluster and destination (`TARA.Domain.Routing`).
- P1-02 YARP Host/Path routing on `TARA.Proxy.Host`, integration tests, and `Run-P1RoutingSmoke.ps1`.
- P1-01 production solution skeleton (`src/DataPlane`, `src/ControlPlane`, `src/Shared`), `global.json`, GitHub Actions CI, `docs/Development/P1-01-solution-ci.md`.
- P0-04 benchmark script and report template (`scripts/Run-P0Benchmark.ps1`, `P0-04-performance-baseline.md`).
- P0-03: threat model, ERD review, health contract, ADR-03–10, TC-P0-03 sign-off checklist.
- P0-02 integration tests: YARP routing, 503 on unhealthy cluster, WebSocket echo, streaming (`tests/TARA.Poc.IntegrationTests`).

- Repository bootstrap and documentation package (v0.1) under `docs/`.
- P0-01 YARP proof-of-concept (`poc/TARA.Poc.Proxy`, `poc/TARA.Poc.MockBackend`).
- ADR-01, ADR-02, ADR-06, ADR-P0-01 (YARP vs ARR, health strict) under `docs/ADR/`.
- Smoke evidence: `docs/Development/P0-01-benchmark.md`.
- Materialize-based console shell `src/TARA.Console` with Persian user guide (HTML) and header/login links.
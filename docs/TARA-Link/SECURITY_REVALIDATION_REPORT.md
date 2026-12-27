# Security Revalidation Report — TARA Link L1.1

> Date: 2026-12-27 (UTC)  
> Result: **Automated security regression PASS; production security sign-off PENDING approval**  
> Scope: L1 Link Management/Resolver security controls revalidated after L1.1 hardening; no independent penetration test was performed.

## 1. Evidence Run

- Full .NET suite: `dotnet test TARA.slnx -c Release --no-build --verbosity minimal`
  - `TARA.UnitTests`: **160 passed / 0 failed / 0 skipped**
  - `TARA.Proxy.IntegrationTests`: **8 passed / 0 failed / 1 skipped** (existing live-Kestrel placeholder)
  - `TARA.Poc.IntegrationTests`: **3 passed / 0 failed / 2 skipped** (existing placeholders)
- Real browser E2E: 3/3 passed including Viewer UI/backend 403 and feature-flag-disabled UI (`E2E_TEST_REPORT.md`).
- Vulnerability scan: `dotnet list TARA.slnx package --vulnerable --include-transitive` (results in section 5).
- New regression tests added in L1.1:
  - `LinkApiIntegrationTests.Viewer_cannot_purge_and_cross_environment_link_access_is_not_found`
  - `LinkResolverProxyTests.Resolver_ignores_spoofed_forwarded_host_headers`
  - `NodeSyncApiTests.Snapshot_etag_changes_with_version_even_when_reverse_proxy_sha_is_identical`
  - DNS state machine tests and concurrency/domain ownership races.

## 2. Controls Revalidated

| Area | Validation performed | Result |
| --- | --- | --- |
| Feature flags fail-closed | `LinkFeatureDisabledTests`: Link endpoints return 404 when flag off, capabilities reports `enabled=false`; Production defaults remain false (`Tara:Link:Enabled` / `ResolverEnabled` default false, sandbox Production has no enabling Link config) | PASS |
| RBAC / least privilege | Viewer gets `links.view`, domains/analytics view only; Viewer create -> 403; Viewer purge -> 403 (new test); UI hides create/settings for Viewer | PASS |
| Tenant isolation | `Tenant_isolation_limits_tenant_operator_and_keeps_global_admin_view`: TenantOperator only lists own tenant links/domains, GET other tenant link -> 404, create with other tenant domain -> 404 | PASS |
| Environment isolation / IDOR | New test: link in env A via env B GET/PUT/DELETE -> 404; delete/purge require correct environment scope | PASS |
| Destructive action guard | Purge requires `links.purge` permission; UI confirm button disabled until explicit acknowledgement; PurgeMinAgeDays config exists | PASS |
| Slug abuse / collisions | Case-insensitive uniqueness, reserved slugs, tombstone cannot be reused until purge, concurrent custom/generated slug tests; SQL unique indexes final authority | PASS |
| URL/SSRF/redirect safety | `LinkRulesTests`: only HTTP/HTTPS, rejects userinfo/control chars/private IP/self-redirect by default; private destination only explicit policy; query policy fixed/allow-list controls; destination validation in integration tests rejects `javascript:`, userinfo, loopback, CRLF, self-host | PASS |
| Host header / forwarded spoofing | New proxy test sends `X-Forwarded-Host`, `Forwarded: host=...`, `X-Original-Host` on unknown host -> not redirected (no 302/Location). Sanitizer strips forwarded headers from clients; resolver matches actual Host | PASS |
| Redirect / error pages / XSS | Error pages escape slug/host; branded 404/410 pages tested in integration + E2E; CSP and security headers configured in resolver; `Cache-Control: no-store` asserted | PASS (automated) |
| Sensitive data redaction | `SensitiveDataRedactorTests` + `SensitiveDataLoggingIntegrationTests`: fenced JSON fail-closed redaction of nested sensitive fields, Bearer/connection strings, URL userinfo/query secrets, headers, exception text | PASS |
| Audit & activity logging | Link mutations write audit/activity events; tests assert audit records; redaction middleware protects logs; activity log nested request body test passes | PASS |
| Idempotency / replay | 20 parallel same-key same-payload replay; 20 same-key different-payload -> 1 winner + conflicts; UI/API duplicate handling | PASS |
| Concurrency / lost update | 7 SQL concurrency tests passed (see `CONCURRENCY_TEST_REPORT.md`) | PASS |
| Snapshot/LKG integrity | Snapshot checksum/tamper tests; HA lab injected invalid `links.json` -> rejected, previous valid version retained and served; rollback works | PASS (lab) |
| Node sync auth | Node login requires node id + API key and registered enabled node; Node token scoped (heartbeat wrong node -> 403, env health -> 403); mTLS tests remain passing | PASS |
| Rate limiting | In-memory fixed-window limiter unit test blocks after limit and returns 429 + Retry-After. See limitations below | PARTIAL |
| Secrets in repo/config | No new secret introduced by L1.1 code/scripts; sandbox dev keys remain existing dev-only values; E2E/HA/load use isolated temp configs and placeholder test keys | PASS |
| Dependency security | Pkcs and OpenTelemetry upgraded and scan clean for runtime projects; one test-only residual advisory documented | PASS with residual |

## 3. Findings Fixed in L1.1

1. **Node snapshot ETag staleness on link-only publish** could prevent hardened nodes from receiving security-relevant link disable/delete updates. Fixed ETag to include snapshot version; regression test added.
2. **Node Agent ETag cached before successful ack** could skip retrying a failed apply. Fixed to set ETag only after LKG write + successful ack.
3. **LKG file replacement race** could cause `UnauthorizedAccessException` on atomic replace while watcher/reader held file; hardened `AtomicFile` + shared read mode + retries, preserving fail-closed checksum rejection.
4. **Sandbox config precedence allowed JSON to override environment variables**, risking deployment overrides not being honored. Re-applied environment variables after sandbox JSON.
5. **Frontend ETag casing mismatch** (`eTag` vs `etag`) broke update precondition flow; fixed contract serialization and verified E2E edit + publish.
6. **DNS verification failure state** could mislead/rotate tokens; hardened status mapping and verification state machine.

## 4. Residual Security Risks / Pending Items

1. **Rate limiter is not distributed and operates per-node.** `InMemoryLinkRateLimiter` is per Proxy process: effective cluster limit = configured limit × active nodes, resets on restart, and cannot enforce a global quota; a client can distribute traffic across nodes. It must not be described as distributed. Redis/distributed rate limiting is explicitly **L2 / requires approval**.
2. **Client IP behind IIS/VIP/trusted proxy.** `AddTaraForwardedHeaders` currently clears trusted proxies/networks and middleware strips all forwarded headers before `UseForwardedHeaders`; `RemoteIpAddress` is the direct peer. Behind IIS/VIP, link rate limiting and visitor keys may key on the proxy address rather than the real client. A trusted-proxy allowlist design (preserving forwarded headers only from configured trusted hops) is recommended and requires approval/implementation before production abuse controls rely on per-client limits.
3. **Test-only vulnerable dependency:** `Microsoft.AspNetCore.WebUtilities 2.3.0` (transitive in `TARA.UnitTests`, GHSA-6527-9fp8-r4x6, Moderate). Not shipped in runtime artifacts; fixing it requires an additional dependency upgrade not in the original authorized list -> Pending approval.
4. Real DNS/TLS validation and production certificate chain are Pending (`DNS_TLS_VALIDATION_REPORT.md`). No independent penetration test / DAST / full WCAG audit has been executed.
5. AdminApproval verification is a privileged manual bypass by design; it requires `links.domains.verify` and evidence, audited, and should be restricted in production process/runbook.
6. Custom DNS resolver lacks DNSSEC/EDNS/DoH; recommend managed resolver in L2.

## 5. Dependency Vulnerability Scan Snapshot (2026-12-27)

Upgrades applied (authorized): `System.Security.Cryptography.Pkcs` -> `9.0.21` (direct reference in `TARA.Persistence`); OpenTelemetry -> `Extensions.Hosting 1.15.3`, `Instrumentation.AspNetCore 1.15.2`, `Instrumentation.Http 1.15.1`, `Instrumentation.Runtime 1.15.1`, `Exporter.OpenTelemetryProtocol 1.15.3`, `Exporter.Prometheus.AspNetCore 1.15.3-beta.1`. Lock files refreshed.

`dotnet list TARA.slnx package --vulnerable --include-transitive`:

- Runtime/production projects (`TARA.Management.API`, `TARA.Persistence`, `TARA.Proxy.Host`, `TARA.LinkResolver`, `TARA.Telemetry`, etc.): **no vulnerable packages** reported.
- `TARA.UnitTests`: `Microsoft.AspNetCore.WebUtilities 2.3.0` Moderate `GHSA-6527-9fp8-r4x6` remains (test-only).

## 6. Sign-off Status

Technical controls tested in this phase are green, but security sign-off for Production release remains **PENDING** because rate limiter/trusted-proxy design, DNS/TLS production evidence, and approval of residual risk (test-only advisory) are required.

## L1.2 Security Revalidation Addendum (2026-12-27)

### 1. Trusted Proxy / Forwarded Headers (Shared Infrastructure)

- Implemented `TaraForwardedHeadersPolicy` and updated `TaraForwardedHeadersExtensions` in `TARA.Runtime.Configuration` (shared Proxy Host infrastructure; no new packages).
- Default remains fail-closed: no trust; all client forwarded headers stripped; `KnownProxies`/`KnownNetworks` optional allowlist with CIDR validation (`/0` rejected), configurable `ForwardLimit` (1..32), header type toggles, mandatory peer match, ASP.NET Core chain validation and sanitizer ordering.
- Eight direct tests pass (`TaraForwardedHeadersTests`): default loopback spoof stripped, trusted IP, trusted CIDR, untrusted peer, invalid/wildcard fail-closed, multi-proxy chain, spoofed leftmost entry not selected, disabled header types stripped.
- Documentation: `TRUSTED_PROXY_GUIDE.md` (IIS, VIP/L4/L7, reverse proxy, Cloudflare, multi-hop, client IP for rate limiter/analytics, operational checks).

### 2. Rate Limiter Policy

- Retained in-memory per-node fixed-window limiter for L1 MVP; documented per-node limit = configured limit × active nodes, resets on restart, no distributed/global guarantee, resolved client IP extraction, and edge/IIS/VIP layered limits.
- **Not implemented:** distributed/global limiter (Redis forbidden in L1 hot path; L2/D-01 requires approval). If a strict global production quota is required, it is a Release Blocker with proposed SQL-authoritative/durable-reservation design in `L2_DECISION_REVIEW.md`.

### 3. OpenAPI Contract Security

- All 30 Link operations across 21 paths now declare typed success responses, validation/auth/conflict/precondition/policy/rate-limit/not-found error responses, ETag response headers where applicable, Idempotency-Key and If-Match request headers, and pagination schema.
- Contract tests assert schemas/statuses/headers and snapshot equivalence to `docs/API/management-openapi.v1.json`; no breaking API changes were introduced (additive metadata + typed DTOs with identical JSON shapes).

### 4. Snapshot / Rollback Security Review (L1.2)

| Control | Finding / Action |
| --- | --- |
| Checksum validation | **Bug found/fixed:** LKG loader hashed raw `snapshot.json` bytes while manifest SHA was canonical `ReverseProxy` hash, so Production LKG was rejected (`checksum mismatch`); Development silently fell back to appsettings. Loader now parses JSON, validates canonical `ReverseProxy` hash against manifest `Sha256`, rejects tamper, validates root/object structure. 5 loader tests pass. |
| Atomic publish / file replacement | `AtomicFile` unique temp + write-through + retry + shared-delete readers (L1.1). L1.2 writes immutable `snapshot.v{N}.json` and atomically swaps `active.json` manifest, so a crash before manifest swap cannot overwrite last known-good snapshot. Legacy `snapshot.json` manifests still accepted with canonical hash validation. |
| Manifest path safety | Rejects `manifest.File` that is not exact legacy `snapshot.json` or `snapshot.v{version}.json`, preventing path traversal/arbitrary file reads; `Path.GetFullPath` containment check added. |
| Snapshot Version / ETag | Node snapshot ETag = `"<version>-<sha256>"` (L1.1 fix retained), changes for every publish/rollback including link-only changes. |
| Rollback Authorization | Rollback endpoint requires Admin policy + production approval gate when applicable + audit/outbox; only active version is served to nodes (no arbitrary version pull). |
| Replay Protection / Stale Config | Node sync requires Node JWT scoped to self (or mTLS certificate binding); TLS server validation must remain enabled in staging/production (`DangerousSkipServerCertificateValidation` dev-only must be false). Old snapshot responses cannot be pulled by version; nodes only receive active version. **Observability gap:** content version number is reused on authorized rollback, so monitoring cannot distinguish rollback to v1 from stale v1 by number alone; proposal: monotonic `PublishSequence`/activation epoch in ADR (not changed in L1.2 to avoid unapproved schema/versioning change). |
| Last Known Good | Invalid `links.json`/snapshot rejected with warning; previous valid in-memory/LKG retained; Node only commits ETag after apply+ack; HA lab and loader tests confirm; `TaraProxyConfigProvider` and `TaraGatewayPolicyProvider` now create missing `lkg` dir before watcher and use shared-delete reads. |
| Configuration Expiration Policy | No automatic LKG expiry: retaining last known-good config preserves availability during control-plane outages (fail-closed only on invalid checksum). Staleness must be detected via node `/health/details` `snapshotVersion`, node heartbeat/`LastSeenUtc`, and alerts on version lag; staging must verify alerting. Optional max-staleness policy requires product/ops approval (not added). |
| Multi-file publish atomicity | DB version/state commit is transactional; each LKG file write is atomic; set of `snapshot`/`links`/`gateway` files is not one filesystem transaction. Immutable versioned snapshot + manifest pointer mitigates partial publish; residual risk documented for crash between independent LKG files (nodes retry due ack/ETag; management LKG backup/restore recommended). |
| Configuration precedence | Environment variables override sandbox JSON (L1.1 fix) so deployment overrides work; secrets must use environment/secret store, not repo files. |

### 5. Analytics Dispatcher Throughput Fix

- Load test with analytics enabled at 500 RPS exposed queue growth (immediate depth 4,095, after 1.5 s still 3,695; no drops initially) because `LinkEventDispatchService` always slept `FlushIntervalMs` after each 200-event batch (~200 events/s max).
- Fixed to treat flush interval as idle delay: when channel has backlog, drain immediately; only delay when empty.
- Re-test at 500 RPS: immediate queue 288 → settled 0 in 1.5 s, 0 events dropped, P95 4.83 ms (vs 4.6 ms analytics off). At 1000 RPS: immediate 218 → settled 0, 0 dropped, P95 19.58 ms. No new package/feature; no L2 transport added.

### 6. Dependency Advisory Remediation

[`Microsoft.AspNetCore.WebUtilities 2.3.0` / CVE-2026-118750] resolved by removing obsolete test-only `Microsoft.AspNetCore.Http` 2.3.0 package and using .NET 10 shared framework (`FrameworkReference`) in tests. All projects scan clean; no runtime dependency change; no suppression. See `DEPENDENCY_SECURITY_ASSESSMENT.md`.

### 7. Residual Risks / Pending Security Sign-off

1. Per-node rate limiter limitations; global strict quota remains a Production policy decision/Release Blocker if required.
2. Management API does not currently consume trusted forwarded headers; behind IIS/VIP its per-IP fallback limiter sees direct peer. Enable shared middleware there only after review/approval and staging test.
3. No independent penetration test/DAST, no production DNS/TLS validation, no staging backup/restore/rollback drill yet.
4. `DangerousSkipServerCertificateValidation` and dev auth must be disabled in staging/production config (verify in deployment checklist).
5. Snapshot multi-file non-transactional publish and absence of LKG max-staleness policy documented; PublishSequence proposal pending ADR.
6. Staging/Production must block `/health/details` and `/metrics` on Proxy (currently anonymous) and Management `/health/details`/`/metrics` from public internet; IIS/VIP/firewall controls required (documented in Staging Plan/Trusted Proxy Guide).

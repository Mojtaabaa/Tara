# Destination Health Design (L3)

> Active/passive health evaluation for TARA Link destinations with SSRF-safe probing, hysteresis and observable state.

## 1. Health States

| Status | Meaning | Routed when health-aware? |
| --- | --- | --- |
| `Unknown` | No probe/override yet, or stale state | No |
| `Healthy` | Expected status observed within limits | Yes |
| `Degraded` | Below failure threshold or latency above `DegradedLatencyMs` | Yes when `RequireHealthy=false`; No when `true` |
| `Unhealthy` | Failure threshold met / cooldown active | No |
| `Disabled` | Manual override / disabled state | No |

- State is stored per destination in `LinkDestinationHealthStates` and reflected into the compiled snapshot as `LinkResolverDestinationHealth(Status, CheckedUtc, ValidForSeconds)`.
- `ValidForSeconds = max(IntervalSeconds * 3, 30)` (computed by compiler). At evaluation time, state older than `ValidForSeconds` is treated as `Unknown` and excluded when the link is health-aware (`health_stale`).
- Destinations without a health policy are unaffected by health-aware routing.
- Manual override accepts only the five statuses (case-insensitive normalized); `LastCheckManual=true` prevents worker probing until changed. History row source can be `ActiveProbe`, `ManualProbe`, or `ManualOverride`.

## 2. Probe Policy Configuration

`LinkHealthCheckPolicies` fields and limits:

| Field | Range / Default | Purpose |
| --- | --- | --- |
| `Method` | GET / HEAD (default GET) | HEAD skips body read; body size still bounded for GET |
| `HealthCheckPath` | relative path starting `/`, ≤1024, no whitespace/control | Appended to destination URL |
| `TimeoutMs` | 100–30000 (default 3000) | Per probe total timeout |
| `IntervalSeconds` | 5–3600 (default 30) | Normal probe interval; also valid-for window base |
| `ExpectedStatusCodes` | 1–10 codes 100–599 (default 200) | Success criteria |
| `FailureThreshold` | 1–20 (default 3) | Consecutive failures to become Unhealthy (earlier failures are Degraded) |
| `RecoveryThreshold` | 1–20 (default 2) | Consecutive successes required to recover from Unhealthy to Healthy/Degraded |
| `CooldownSeconds` | 0–3600 (default 30) | Delay between probes while Unhealthy = max(Interval, Cooldown) |
| `MaxResponseSizeBytes` | 1024–1048576 (default 65536) | Hard cap while streaming response body; over limit fails (`response_too_large`) |
| `AllowPrivateNetwork` + `AllowedPrivateHosts` | false default; ≤20 exact hosts/IPs | Explicit allowlist for private/loopback destinations only |
| `DegradedLatencyMs` | 1–60000 or null | Successful probe slower than threshold => Degraded |
| `FollowRedirects` / `MaxRedirects` | false / 0 default; 0–5 | Optional manually followed redirects; each hop revalidated |
| `Enabled` | false default | Disabled policy skipped by worker and manual probe rejects |

- Policy names unique per environment + tenant scope; in-use policy deletion is `409 health_policy_in_use`.
- Tenant-scoped policies visible only to that tenant; environment policies visible to all tenants in environment.

## 3. Probe Worker and Lifecycle

- Hosted service `LinkDestinationHealthProbeHostedService` runs on Management API when `Tara:Link:Enabled`, `Tara:Link:Routing:Enabled`, `Tara:Link:Health:Enabled` and `Tara:Link:Health:ProbeWorkerEnabled=true`.
- Each cycle (`WorkerIntervalSeconds`, default 2s clamped 1–60) selects up to `MaxConcurrentProbes` (default 4, clamped 1–32) eligible destinations: enabled destination with enabled policy, enabled non-quarantined link, not manually overridden, due by `NextProbeUtc` (or interval since last check).
- Concurrency is bounded by a semaphore; per-cycle tasks run in parallel up to candidate cap.
- Manual probe endpoint runs the same runner synchronously (`POST .../destinations/{id}/health/probe`, `links.routing.manage`).
- On each result: `RecordProbeResultAsync` updates consecutive counters, status transitions, `NextProbeUtc`, last success/failure/latency/error, appends history, emits outbox notification when status changes, invalidates cache.
- Failure status progression: first failures (< FailureThreshold) => `Degraded`; at threshold => `Unhealthy`; while Unhealthy continued failures stay Unhealthy and use cooldown delay. Success while Unhealthy increments successes and stays Unhealthy until `RecoveryThreshold`, then Healthy (or Degraded if latency exceeds threshold). Success while healthy/degraded resets failures and sets Healthy/Degraded.

## 4. SSRF / DNS Rebinding Controls

Implemented in `LinkDestinationProbeRunner` (`src/ControlPlane/TARA.Management.API/Links/LinkDestinationHealthProbeService.cs`):

1. Only `http`/`https` absolute URLs accepted; userinfo rejected; missing host rejected.
2. Metadata hostnames/IPs always blocked (`metadata`, `metadata.google.internal`, `instance-data`, `169.254.169.254`, `169.254.170.2`, `fd00:ec2::254`).
3. **All** DNS-resolved IPs are inspected (including IPv4-mapped IPv6 normalization): any metadata address rejects; loopback/link-local/private/unique-local/CGNAT/multicast/unspecified/broadcast rejects unless `AllowPrivateNetwork=true` AND host is in `AllowedPrivateHosts` (and for IP literals matched explicitly). One blocked address rejects the target (prevents round-robin rebinding bypass).
4. Validate resolves target host and returns one vetted IP; `SocketsHttpHandler.ConnectCallback` creates a socket directly to that pinned IP/port — no second DNS lookup between validation and connect (DNS-rebinding safe).
5. `AllowAutoRedirect=false`; redirects followed only if policy enabled, limited to `MaxRedirects` (≤5), and every `Location` target is revalidated with the same SSRF rules.
6. `AutomaticDecompression=None`; response headers length capped; body streamed with `MaxResponseSizeBytes` cap; total timeout via linked `CancellationToken`; fixed `User-Agent: TARA-Link-HealthProbe/1.0`; errors return bounded reason codes (e.g. `ssrf_private_network_blocked`, `ssrf_metadata_blocked`, `dns_failure`, `timeout`, `response_too_large`, `unexpected_status_503`, `request_failed`).

Unit evidence: `LinkL3HealthProbeTests` covers scheme/userinfo/metadata/private/loopback/IPv6/CGNAT/mixed-address rejection, explicit private host allowlist, real loopback HTTP server success, unexpected status, oversized response and timeout.

## 5. Status Events, Metrics, and API

- Outbox event types: `tara.link.destination.health.unhealthy`, `tara.link.destination.health.recovered`, `tara.link.destination.health.changed` with environment/link/destination/previous/status/utc payload (no secrets).
- Metric: observable gauge `tara_link_destination_health` labeled by normalized status, refreshed after each probe.
- Endpoints:
  - `GET /environments/{env}/link-routing/health/overview` (all visible destinations + latest status)
  - `GET /environments/{env}/links/{linkId}/destinations/{destinationId}/health`
  - `GET .../health/history?limit=...`
  - `POST .../health/probe` (manage)
  - `POST .../health/override` (manage)
  - `GET|POST|PUT|DELETE /environments/{env}/link-health-policies[/{id}]` (ETag on get/update/delete, manage permission for writes).
- Limitation: active probing runs in Management Control Plane (not Node Agent) in L3; probe results propagate to Data Plane only when a snapshot is published (or via current snapshot state captured at publish). Staging real-network probe lab and multi-node propagation remain operational validation work.

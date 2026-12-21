# ADR-P0-01: Strict availability and HTTP 503 when no healthy destination

## Status

Accepted — normative summary in **ADR-05**; PoC validated in P0-01/P0-02

## Context

SRS P1-06 and product rules require **503** when no eligible healthy destination exists; no silent fallback to unhealthy backends. SAD warns against unverified `HealthAndUnknown` defaults.

## Decision (intent)

- Set `AvailableDestinationsPolicy` to **`HealthyAndUnknown`** (not YARP default **`HealthyOrPanic`**) so exhausted healthy destinations yield **HTTP 503** instead of panic-forwarding.
- Use YARP active health checks with consecutive failure policy on load-balanced clusters.
- **Gap (P1):** `HealthyAndUnknown` may still route to **Unknown** destinations before the first probe; TARA SRS requires Unknown to be ineligible — implement a **custom `IAvailableDestinationsPolicy`** in Phase 1 (P1-06).
- Document observed status codes in P0-02 when all backends fail health or are stopped.

## PoC configuration

Clusters `cluster-lb-rr` and `cluster-lb-lr` enable active probes to `/health` on mocks. Mocks return **503** when `TARA_UNHEALTHY=true`.

## Verification

Manual procedure in `poc/README.md`; formal pass/fail recorded in `docs/Development/P0-01-benchmark.md` after test execution.

## References

https://learn.microsoft.com/en-us/dotnet/api/yarp.reverseproxy.health.healthcheckconstants.availabledestinations
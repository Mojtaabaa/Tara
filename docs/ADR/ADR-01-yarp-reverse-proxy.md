# ADR-01: Use YARP as the reverse proxy engine

## Status

Accepted (P0-01)

## Context

TARA must terminate HTTP/HTTPS, route by host and path, load-balance across destinations, and support health-based filtering without implementing a full proxy from scratch.

## Decision

Adopt **Microsoft YARP** (`Yarp.ReverseProxy` **2.3.0** on **.NET 10**) inside `TARA.Proxy.Host` (production) and validate in `poc/TARA.Poc.Proxy`.

## Consequences

- Configuration maps to YARP routes/clusters; custom policies extend YARP load balancing.
- Health and 503 semantics must be verified per YARP version (see ADR-P0-01-health-strict.md).
- IIS ARR remains a comparison baseline only, not the data-plane runtime.

## References

- SRS P0-01, SAD ADR-01
- https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/yarp/
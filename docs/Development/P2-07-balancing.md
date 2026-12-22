# P2-07 — Load balancing policies

| Policy | Name in Console | Notes |
|--------|-----------------|-------|
| Round-robin (YARP built-in) | `RoundRobin` | Default YARP |
| Weighted RR | `WeightedRoundRobin` | `Metadata.Weight` 1–100 |
| IP hash | `IpHash` | Client IP modulo |
| Consistent hash | `ConsistentHash` | Rendezvous hash; optional header `X-Tara-Consistent-Hash-Key` |
| Weighted least requests | `WeightedLeastRequests` | Lowest in-flight picks / weight |
| Least requests (YARP) | `LeastRequests` | Built-in |

Set cluster **Load balancing policy** in console or API when creating/editing clusters.
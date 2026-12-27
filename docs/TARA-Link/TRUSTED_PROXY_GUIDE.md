# Trusted Proxy & Forwarded Headers Guide — TARA Link

> Scope: shared TARA Proxy Host infrastructure (`TARA.Runtime.Configuration`), implemented in L1.2 without new runtime packages. Applies to TARA Link Rate Limiter, analytics visitor key, upstream forwarding and YARP/Gateway request identity.

## 1. Security Model (Fail-Closed by Default)

Forwarded headers are **never trusted unless the immediate TCP peer is an explicitly configured proxy IP or network** and `Tara:ForwardedHeaders:Enabled=true`.

- Default configuration (no section or `Enabled=false`): all `X-Forwarded-For`, `X-Forwarded-Proto`, `X-Forwarded-Host`, `X-Forwarded-Prefix`, `X-Real-IP` and `Forwarded` headers sent by clients are stripped before `UseForwardedHeaders`. `Connection.RemoteIpAddress` stays the direct peer address.
- `Forwarded` (RFC 7239), `X-Real-IP`, and `X-Forwarded-Prefix` are always stripped; TARA does not consume them.
- When enabled, only `X-Forwarded-For`, `X-Forwarded-Proto`, `X-Forwarded-Host` (configurable per header) are retained, and only when the immediate peer matches `KnownProxies` or `KnownNetworks`.
- ASP.NET Core `ForwardedHeadersMiddleware` validates the proxy chain using the same known proxies/networks and `ForwardLimit` (right-to-left processing); untrusted/spoofed left-side entries are not selected as the client IP.
- Invalid entries are ignored with a warning. `0.0.0.0/0` and `::/0` (or any `/0`) are rejected as "trust all" attempts. If `Enabled=true` but no valid proxy IP/network remains, the policy logs a warning and trust is disabled (fail-closed).
- Policy is constructed at Proxy Host startup from configuration; restart the Proxy service after changing allowed proxy lists.
- `AddTaraUpstreamForwardedHeaders` replaces upstream `X-Forwarded-For/Proto/Host` with the resolved values for non-Link YARP traffic.

## 2. Configuration Reference

Section: `Tara:ForwardedHeaders`

| Key | Default | Meaning |
| --- | --- | --- |
| `Enabled` | `false` | Must be `true` to trust forwarded headers from configured proxies |
| `KnownProxies` | `[]` | Exact proxy IP addresses (string array; IPv4/IPv6; IPv4-mapped IPv6 normalized) |
| `KnownNetworks` | `[]` | CIDR networks of proxies (string array; prefix length must be 1..32/128; `/0` rejected) |
| `ForwardLimit` | `1` | Number of proxy entries to process; valid 1..32; set to number of proxy hops you operate |
| `AcceptXForwardedFor` | `true` | Keep/apply `X-Forwarded-For` from trusted proxies |
| `AcceptXForwardedProto` | `true` | Keep/apply `X-Forwarded-Proto` from trusted proxies |
| `AcceptXForwardedHost` | `true` | Keep/apply `X-Forwarded-Host` from trusted proxies |

Example (IIS/VIP on dedicated management network):

```json
{
  "Tara": {
    "ForwardedHeaders": {
      "Enabled": true,
      "KnownNetworks": ["10.20.0.0/24"],
      "KnownProxies": ["127.0.0.1", "::1"],
      "ForwardLimit": 1,
      "AcceptXForwardedFor": true,
      "AcceptXForwardedProto": true,
      "AcceptXForwardedHost": true
    }
  }
}
```

Environment variable equivalent (deployment override):

```text
Tara__ForwardedHeaders__Enabled=true
Tara__ForwardedHeaders__KnownNetworks__0=10.20.0.0/24
Tara__ForwardedHeaders__KnownProxies__0=127.0.0.1
Tara__ForwardedHeaders__ForwardLimit=1
```

## 3. Deployment Topologies

### 3.1 Direct Kestrel / no proxy

- Leave `Tara:ForwardedHeaders:Enabled=false` (default).
- Clients cannot influence `RemoteIpAddress`, scheme or Host via forwarded headers.
- Do not enable unless a trusted proxy is actually in front of the node.

### 3.2 IIS 10 reverse proxy (single hop)

- Run Proxy Host behind IIS (or on same node where IIS connects from loopback): configure `KnownProxies` with `127.0.0.1`/`::1` or the IIS node IP.
- Configure IIS/ARR (or the site's reverse-proxy rule) to write `X-Forwarded-For` with the actual client IP (not blindly preserve a client-supplied header), set `X-Forwarded-Proto: https`, and `X-Forwarded-Host` to the external short-link host.
- Set `ForwardLimit=1` (only IIS is trusted). Ensure Kestrel/Proxy port is bound to loopback/private interface and firewall blocks direct client access.
- Do not put the node's own public NIC IP in `KnownProxies` if clients can connect directly to Kestrel on it.

### 3.3 Hardware/Software VIP or L4/L7 Load Balancer

- **L4/transparent VIP:** client IP may be preserved as the TCP peer; forwarding may be unnecessary. If the VIP terminates/proxies at L7 and injects headers, add the VIP egress IP(s) or dedicated LB network to `KnownProxies`/`KnownNetworks`.
- **L7 VIP:** ensure the VIP **overwrites** (or safely appends to) client `X-Forwarded-For`, sets Proto/Host, and prevents direct origin access. Use `ForwardLimit=1` for one VIP hop.
- **VIP + IIS (two hops):** list both VIP egress range/IP and IIS node IP(s); set `ForwardLimit=2`; verify the chain is `client, VIP` (IIS appends client) or `client, IIS` as expected by your configuration. Never set `ForwardLimit` higher than the actual number of trusted hops allowed by ACL/firewall.
- Rate limiting is per Proxy node and keyed by resolved `RemoteIpAddress`; if the VIP preserves client IP at L4, the real IP works even with forwarded headers disabled.

### 3.4 Generic reverse proxy (nginx/HAProxy)

- Configure the proxy to overwrite `X-Forwarded-Proto`/`X-Forwarded-Host` and set `X-Forwarded-For` from the connection remote address (e.g. `proxy_set_header X-Forwarded-For $remote_addr;` for single hop, or append only from trusted upstream chain).
- Restrict Proxy Host firewall to the reverse proxy address(es); add those exact IPs/CIDRs to the TARA allowlist.
- Do not accept client-supplied `X-Forwarded-Host`/`X-Forwarded-For` through the proxy without sanitization.

### 3.5 Cloudflare or other CDN/WAF

- Only accept connections from **Cloudflare's published IP ranges** for the account; update `KnownNetworks` from official Cloudflare IP lists (do not cache stale lists indefinitely; schedule review) and block direct-to-origin traffic with firewall/Cloudflare Tunnel/Authenticated Origin Pulls/mTLS.
- Cloudflare sets `X-Forwarded-For` (and `CF-Connecting-IP`). TARA's standard path consumes `X-Forwarded-For`; `CF-Connecting-IP` is **not** trusted directly by ASP.NET Core and is not in the trusted-header set.
- If Cloudflare is in front of IIS, either let Cloudflare connect to IIS (IIS hop) or terminate at an edge that overwrites XFF with the verified client IP. Add the actual sending hop network(s) to `KnownNetworks` and set `ForwardLimit` to the real hop count (usually 1 for Cloudflare -> origin). Ensure origin closes direct access; otherwise an attacker can connect directly with spoofed headers. A `0.0.0.0/0` network is rejected by TARA.
- Prefer TLS to origin (Full Strict) and keep `/health/*` on the management network only; do not expose internal health details publicly for validation convenience.

### 3.6 Multi-proxy chain example

`client -> edge VIP (10.20.0.10) -> IIS (10.20.0.20) -> TARA Proxy Host`

```json
{
  "Tara": {
    "ForwardedHeaders": {
      "Enabled": true,
      "KnownProxies": ["10.20.0.10", "10.20.0.20"],
      "ForwardLimit": 2
    }
  }
}
```

Only connections arriving from `10.20.0.10` or `10.20.0.20` are trusted; a direct client connection carrying spoofed headers is stripped. If the chain has more entries than `ForwardLimit`, ASP.NET Core will not accept the excess chain as configured; test your exact topology in staging.

## 4. Client IP Resolution Consumers

After `UseTaraSpoofedForwardedHeaderSanitizer()` and `UseForwardedHeaders()`, the resolved `HttpContext.Connection.RemoteIpAddress` is the accepted client IP and is used by:

- Link resolver rate limiter key: `domain.Host | RemoteIpAddress` (in-memory per Proxy node, fixed-window; see section 6).
- Analytics visitor key: HMAC-SHA256 of `yyyyMMdd | RemoteIpAddress | User-Agent` with `VisitorSalt` (no raw IP stored).
- Forwarded headers to upstream YARP destinations (overwritten with resolved remote IP).
- Management API `LinkApiRateLimitFilter` fallback key when authenticated user claim is absent (Management API does not currently register a forwarded-header middleware; behind IIS/VIP the Management API sees the direct peer unless shared middleware is enabled there in a future approved change).

## 5. Verification Test Matrix (Executed)

Automated tests in `tests/TARA.Proxy.IntegrationTests/Security/TaraForwardedHeadersTests.cs` (all pass):

1. Default/empty configuration strips spoofed headers even from loopback — client IP/proto/host remain direct connection values.
2. Configured exact `KnownProxies` IP resolves client IP, scheme and host from `X-Forwarded-*`.
3. Configured `KnownNetworks` CIDR resolves client IP.
4. Untrusted peer with spoofed headers is ignored and headers stripped.
5. Invalid/wildcard (`0.0.0.0/0`, invalid CIDR) configuration fails closed (no trust).
6. Multi-proxy chain with `ForwardLimit=2` resolves the first untrusted client from the right.
7. Spoofed leftmost entry in a trusted chain is not selected as client IP.
8. Disabling a forwarded header type strips it even from a trusted proxy while still accepting enabled header types.

Staging validation checklist (real server/VIP/IIS/Cloudflare path):

- Direct request to Proxy Host with `X-Forwarded-For`/`X-Forwarded-Proto` spoofed -> resolver/analytics see direct IP, not spoofed.
- Request through trusted proxy -> `/health/details` doesn't expose IP; verify via a test link/request logs or a temporary diagnostic route in staging only, or rate-limit/analytics behavior with known client IP. Do not expose client IPs publicly.
- Two-hop chain with configured `ForwardLimit=2` -> expected client IP; extra spoofed leftmost entry ignored.
- Invalid config in staging (temporary) -> warning log and fail-closed.

## 6. Rate Limiter Policy (L1 MVP)

- Implementation: `InMemoryLinkRateLimiter` in the Proxy process. Limit is per **Proxy node**, fixed 1-minute window, keyed by `domain.Host | resolved client IP`; defaults `Tara:Link:RateLimit:DefaultRequestsPerMinute=600` (domain override `RateLimitPerMinute` per domain DTO; 1..100000).
- **Per-node behavior:** Effective cluster limit = configured limit × active nodes; an attacker can split traffic across nodes to exceed any single-node limit. Active-active nodes do not share counters.
- **Restart behavior:** counters reset on Proxy restart (new window starts at the next minute boundary; no persistence).
- **Per-node vs Global:** this is **not** a global/distributed limiter. For L1 MVP per-node protection is retained as documented; Distributed Rate Limiting is **not** implemented in L1/L1.2 (Redis remains forbidden in the hot path; L2/D-01 requires approval). If Product/Security requires a strict global quota for Production, it is a **Release Blocker** requiring an approved design (e.g. Redis/Lua or SQL-backed atomic counters with SLO/consistency analysis), not a silent L1 claim.
- **Edge/IIS/VIP layered limits:** configure coarse limits at IIS Dynamic IP Restrictions / VIP/WAF/CDN in front of TARA as defense-in-depth; remember TARA's per-node limit is complementary and uses the resolved client IP from section 4. Do not rely on TARA for global DDoS protection; use edge rate limits and connection limits.
- **API Rate Limiter (Management API):** `LinkApiRateLimiter` is also in-memory per Management API process, keyed by authenticated username (fallback RemoteIpAddress), default 600/min; same per-process/restart limitations. Management API behind IIS/VIP does not currently trust forwarded headers (see section 4).

## 7. Operational Notes & Troubleshooting

- Config changes require Proxy restart; policy logs warning messages with prefix `TARA forwarded headers:` for invalid entries/empty allowlist.
- If real client IP is not visible: confirm firewall allows only the configured proxy, confirm peer IP matches `KnownProxies`/`KnownNetworks` (NAT may change source IP), confirm proxy writes XFF rather than deleting it, and confirm `ForwardLimit` matches hop count.
- `X-Real-IP` and `Forwarded` are intentionally not used; do not build monitoring/rate limits on them.
- Never set `KnownNetworks` to `0.0.0.0/0` or `::/0` (rejected) or bypass the sanitizer/`UseForwardedHeaders` ordering.
- No new package was added for forwarded-header handling; uses ASP.NET Core shared framework.

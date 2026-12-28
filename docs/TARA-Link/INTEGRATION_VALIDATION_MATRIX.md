# Integration Validation Matrix - TARA Link RC (RC-07)

> No external system was modified. Local environment availability checked: ports 5672 (RabbitMQ), 6379 (Redis), 5005/8080 (typical RASA) closed; no real RASA endpoint/contract/credentials present. External integration runs are therefore Pending; local test doubles/receivers used only where labelled.

| System | Designed | Implemented Adapter/SDK | Mock-Tested | Contract-Tested | Locally Validated | Staging Validated | Pending / Blocked |
| --- | --- | --- | --- | --- | --- | --- | --- |
| RASA | Yes (`ILinkRasaNotificationClient`, `RASA_INTEGRATION_GUIDE.md`) | Yes (`ConfigurableRasaNotificationClient` HTTP; SSRF/pinning/bounds added RC) | Yes (test double explicitly `Simulated`/`rasa-testdouble`, never `Sent`) | No real contract available | Simulated notification history + SSRF block tests pass; no real delivery | No | **Pending** real contract/endpoint/auth/credentials/delivery E2E |
| RabbitMQ | Yes (existing outbox + broker abstraction `IIntegrationBroker`/RabbitMqPublisher) | Yes existing publisher adapter; L4 outbox reuse | Yes local `LoggingIntegrationBroker` stub used in tests/lab | No broker contract lab | Outbox claim/fan-out behavior locally validated with stub; no actual broker | No | **Pending/Blocked** no local RabbitMQ; real publish/consume/retry/DLQ/backpressure lab |
| Redis | Yes existing cache/rate-limit configuration; L2 fail-closed sensitive-link design | Yes existing Redis code paths (not enabled in local lab) | Tests use fakes/in-memory | No | Not run with real Redis | No | **Pending/Blocked** no local Redis; distributed rate limit/failover/cache validation |
| Webhook (external receiver) | Yes (`WEBHOOK_DESIGN.md`) | Yes delivery client with SSRF/pinning/HMAC/retry/circuit/DLQ/replay | Yes unit tests fake/loopback | Local loopback signature contract verified | Yes local loopback HTTP receiver in E2E + two-process lab; 9 deliveries exactly once under contention | No | **Pending** external/TLS/egress/firewall/real endpoint & failure lab |
| JAM | Mentioned backlog (`LINK-L4-010`), no adapter | No (not implemented) | No | No | No | No | **Pending/Not implemented** (backlog; no external change) |
| TMS | Same (`LINK-L4-010`) | No | No | No | No | No | **Pending/Not implemented** |
| LMS | Same (`LINK-L4-010`) | No | No | No | No | No | **Pending/Not implemented** |
| RAAVI | Backlog `LINK-L4-009` signed AuthZ integration | No | No | No | No | No | **Pending/Not implemented** |
| CDN | Backlog `LINK-L4-009` signed URL/AuthZ | No | No | No | No | No | **Pending/Not implemented** |
| PRTG | Observability/PRTG backlog `LINK-L4-014` | Metrics/health endpoints exist existing TARA; no PRTG-specific integration | No | No | No | No | **Pending** PRTG/alert integration & runbook validation |
| Other TARA Components (Control Plane/Data Plane/Node Agent/Console) | Yes | Yes (snapshots/LKG/API/console) | N/A | Existing contracts | Yes: HA lab 15/15, E2E 10/10, RC two-process lab 9/9 | No | Staging multi-host/HTTPS validation Pending |

## Notes
- RASA test double: `Simulated` provider `rasa-testdouble`; never claim real `Sent`.
- Webhook HMAC verification independently recomputed in E2E/lab; at-least-once semantics documented; no exactly-once claim.
- Local loopback webhook and two-process SQL LocalDB labs are functional evidence only, not external integration validation.
- Required operational follow-ups are tracked in `KNOWN_LIMITATIONS.md` and `PRODUCT_BACKLOG.md` L4 ops items/`LINK-OPS-001..011`.

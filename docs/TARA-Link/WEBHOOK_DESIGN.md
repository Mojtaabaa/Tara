# Webhook Design - TARA Link L4

> Status: Implemented, Automatically Tested, Locally Validated with loopback receiver (E2E). Real external endpoint/staging/multi-node Pending.

## 1. Goals

Asynchronous, signed, at-least-once webhook delivery from lifecycle events, isolated from the redirect hot path, with explicit SSRF controls, secret rotation, bounded retries, dead-lettering, manual replay and delivery history.

## 2. Data Model

- `LinkWebhookSubscriptions` (`LinkWebhookSubscriptionRecord`): `Id`, `EnvironmentId`, optional `TenantId`/`ApplicationId`, `Name`, `Url`, `EventTypesJson`, `Status` (`Active`/`Paused`), `Description`, `AllowPrivateNetwork`, `AllowedPrivateHostsJson`, `MaxAttempts` (1-10, default 6), `TimeoutSeconds` (1-30, default 10), `SecretProtected` (AES-GCM encrypted; never returned after creation/rotation), `SecretLastRotatedUtc`, audit fields, `RowVersion` ETag.
- `LinkWebhookDeliveries` (`LinkWebhookDeliveryRecord`): `Id`, `EnvironmentId`, `TenantId`, `SubscriptionId`, `EventId`, `EventType`, `Payload` (sanitized envelope JSON), `Status` (`Pending`, `Retrying`, `Succeeded`, `DeadLettered`), `Attempts`, `MaxAttempts`, `LastStatusCode`, `LastError`, `CreatedUtc`, `LastAttemptUtc`, `NextAttemptUtc`, `DeliveredUtc`, `ReplayOfDeliveryId`.

## 3. Subscription Lifecycle API

Base: `/api/v1/environments/{environmentId}/link-webhooks`; requires `links.webhooks.manage` + feature `WebhooksEnabled` + master.

- `GET /link-webhooks` list, `GET /{subscriptionId}` detail (ETag), `POST` create (returns `{ subscription, secret }` once), `PUT /{id}` update with `If-Match`, `DELETE /{id}` with `If-Match`.
- `POST /{id}/pause`, `POST /{id}/resume`, `POST /{id}/rotate-secret`, `POST /{id}/test` (synchronous test delivery).
- `GET /link-webhooks/deliveries?subscriptionId=&status=&page=&pageSize=` (delivery DTO list, newest first), `GET /deliveries/{id}` detail (`payloadPreview`, `payloadSha256`), `POST /deliveries/{id}/retry` manual replay, `GET /link-webhooks/stats` (`ActiveSubscriptions`, `PausedSubscriptions`, `Pending`, `Retrying`, `Succeeded`, `DeadLettered`, `SuccessRatePercent`).
- Validation: absolute http/https URL without userinfo; name/description/event types limits; event types must be in `LinkEventCatalog` (`*` allowed); private network only if global `Tara:Link:Webhooks:AllowPrivateNetworks=true` AND subscription `allowPrivateNetwork=true` AND exact non-wildcard `AllowedPrivateHosts`; max 6 attempts/tests etc.
- Webhook quota: creating a subscription counts against enterprise policy `MaxWebhooks` (tenant override supported; env-level webhook creation uses effective default tenant scope? tests cover tenant policy 0 returning quota error).

## 4. Secret Handling

- Signing secret: random 32 bytes base64url (~43 chars); returned once at create/rotate; stored encrypted (`LinkSecretProtector`, AES-GCM, 12-byte nonce, 16-byte tag, key = SHA-256 of `Tara:Link:Webhooks:SecretEncryptionKey`, min 24 chars; missing/short key causes explicit policy error, never a default key).
- Rotation creates a new secret immediately; old secret stops validating new signatures immediately (no dual-secret acceptance window). Subscription `SecretLastRotatedUtc` recorded; event `tara.link.webhook.secret_rotated` published (no secret).
- Secret never appears in delivery payloads, logs, list/detail DTOs, OpenAPI examples, snapshots or exports.

## 5. Signature and Headers

Outbound request (POST JSON):
- `X-Tara-Event-Id`: event UUID (stable for dedupe across deliveries/retries)
- `X-Tara-Event-Type`: e.g. `tara.link.created`
- `X-Tara-Delivery-Id`: delivery UUID
- `X-Tara-Timestamp`: Unix seconds at send time
- `X-Tara-Signature`: `sha256=<lowercase hex>`
- `User-Agent: TARA-Link-Webhook/1.0`

Canonical string: `{timestamp}.{eventId}.{payload}` (raw body bytes decoded from stored payload). Signature = HMAC-SHA256(secret, canonical), hex lowercase. Receivers must verify in constant time, reject timestamps outside an acceptable window (recommended +/-300 s), and deduplicate by `X-Tara-Event-Id` (at-least-once; retries/replay use same event id, new delivery id for replay).

The test endpoint sends a `tara.link.webhook.test` envelope and reports success only on receiving a 2xx response within timeout. Automated unit tests exercise signature verification via `LinkWebhookService.VerifySignature`; E2E independently recomputes HMAC in Node with the one-time secret and verifies live loopback requests.

## 6. SSRF / Outbound Hardening

- URL scheme http/https only; rejects userinfo, metadata hosts (169.254.169.254 etc.), and validates every resolved IP via shared `LinkAddressPolicy` (`TARA.Common.Links`).
- By default blocks loopback/private/link-local/reserved addresses; private delivery requires all three: global config allow, subscription flag, exact allowed private host match.
- DNS resolution is bounded and performed before connecting; the selected validated IP is pinned in a custom `SocketsHttpHandler.ConnectCallback` (prevents DNS rebinding between check and connect). `AllowAutoRedirect=false`, decompression off, response headers limited, body read bounded, timeout bounded (1-30 s), no proxy auto-use.
- DNS/connect failures on revalidation are handled as delivery failure (retry/dead-letter), never bypassed.

## 7. Delivery Worker, Retry, Circuit Breaker, DLQ

- `OutboxDispatcherHostedService` (5 s poll) calls `FanoutFromOutboxAsync` for each outbox row after broker publish attempt. Fanout parses envelope, extracts environment/tenant/event id, redacts sensitive keys (`password`, `secret`, `token`, `authorization`, `apiKey`, `keyHash`, `cookie`, etc. via `SensitiveKeys`), validates payload size (`MaxPayloadBytes`), matches active subscriptions by environment + tenant scope + event type/wildcard, and inserts `Pending` deliveries idempotently (no duplicate non-replay delivery for same subscription/event).
- `LinkWebhookDeliveryHostedService` runs every `Tara:Link:Webhooks:WorkerIntervalSeconds` (default 2, sandbox 1) and processes up to `WorkerBatchSize` (default 20) due rows in a single scoped `DbContext`.
- Each attempt: pre-check circuit state; increment attempts; validate URL/SSRF; sign; send with timeout; classify 2xx success vs failure. Transient failures schedule `Retrying` with exponential backoff/jitter and bounded `NextAttemptUtc`; terminal failures or max attempts -> `DeadLettered`. Circuit breaker per subscription opens after `CircuitBreakerFailures` (default 5) for `CircuitBreakerSeconds` (default 30), deferring next attempt.
- Manual replay (`POST /deliveries/{id}/retry`) is audited (`tara.link.webhook.delivery_replayed`), creates a new delivery linked via `ReplayOfDeliveryId` (same event id/payload), and returns the new delivery; UI shows replay for DeadLettered/Retrying.
- Test send bypasses subscription event filter and is delivered synchronously; result DTO returns success/status/error/delivery id/duration.

**Important limitation**: the delivery worker processes sequentially within one scoped `DbContext` in this process. Running multiple Management API replicas or parallelizing deliveries safely requires lease claiming/per-delivery scopes (documented operational backlog). Outbox worker itself is also single-instance assumption.

## 8. Observability and Honesty

- Delivery history shows status/attempts/last HTTP/last error and payload preview + SHA-256; stats show counts/success rate.
- Dashboard exposes `FailedWebhooks` (DeadLettered) and `PendingWebhooks`; enterprise events include `tara.link.webhook.delivery_failed`, `tara.link.webhook.subscription_created/updated/paused/resumed/secret_rotated/deleted`, `tara.link.webhook.test_sent`, `tara.link.webhook.delivery_replayed` (retention/cleanup of delivery rows is an operational follow-up).
- Real external endpoint delivery, public CA/TLS validation, proxy/firewall egress, multi-node delivery and secret rotation drills are Pending; local E2E proves signed loopback delivery through real HTTP.

## 9. UI

`/links/webhooks` (create/edit/rotate/test/pause/resume/delete, stats, one-time secret dialog, SSRF/retry honesty hint) and `/links/webhook-deliveries` (filters by subscription/status, delivery detail payload/SHA, replay for dead-letter/retrying; feature/permission aware).

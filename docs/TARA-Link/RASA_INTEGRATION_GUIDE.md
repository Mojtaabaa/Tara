# RASA Integration Guide - TARA Link L4 Notifications

> Status: Port/adapter + standard test double Implemented and Automatically Tested/Locally Validated as **Simulated**. Real RASA contract/endpoint/credentials/integration is **Pending** and not claimed.

## 1. Architecture

- `ILinkRasaNotificationClient` (port) in `src/ControlPlane/TARA.Persistence/Links/LinkNotificationService.cs`.
- `ConfigurableRasaNotificationClient` (real HTTP adapter): used only when `Tara:Integrations:Rasa:Enabled=true` AND `BaseUrl` is a configured absolute http/https endpoint (no userinfo). It POSTs a notification request (channel, recipientRef, templateRef, subject, body, severity, metadata env/rule ids, correlation) to the configured endpoint with bounded timeout/webhook-style HTTP handling, and returns provider result (`Success`, `Simulated=false`, provider `rasa-http`, providerMessageId/error). The external request/response contract has not been validated against a real RASA installation.
- `TestDoubleRasaNotificationClient`: standard fallback when real RASA is not enabled/configured. It returns success with `Simulated=true`, provider `rasa-testdouble`, no external network call.
- Registered via DI in `Program.cs`; notifications worker calls the configured client.

**Honesty rule**: notification rows/messages from the test double are stored as status `Simulated` with provider `rasa-testdouble`; only a successful real adapter call produces `Sent`/`rasa-http`. UI and docs keep these distinct; tests assert the test double never records `Sent`. E2E verifies history shows `Simulated` and `rasa-testdouble`.

## 2. Configuration

```json
{
  "Tara": {
    "Integrations": {
      "Rasa": {
        "Enabled": false,
        "BaseUrl": "",
        "TimeoutSeconds": 5
      }
    }
  }
}
```

- Defaults: disabled (`Enabled=false`), no `BaseUrl` -> test double.
- Production config was not changed; enabling real mode requires owner-provided endpoint, authentication/secret reference (not implemented beyond optional URL config in this phase), network policy, and verified contract.
- Existing notification delivery toggle: master `Tara:Link:Enterprise:Enabled` + `Tara:Link:Enterprise:NotificationsEnabled`.

## 3. Notification Rules

Base `/api/v1/environments/{environmentId}/link-notification-rules` (requires `links.integrations.manage` + feature):
- Fields: `name`, `eventType` (validated `tara.link.*` or `*`), `channel` (`Email`, `Sms`, `Notification`), `severity` (`Low`, `Medium`, `High`, `Critical`), `recipientRefs` (1-20 references, no raw emails/phones enforced by convention: non-whitespace references <=128 chars), `templateRef`, `enabled`, `dedupWindowSeconds` (default 300), `cooldownSeconds` (default 60), optional `tenantId` (admin-created env-wide or tenant-scoped; tenant-scoped admin users cannot cross tenant).
- CRUD with ETag/If-Match; delete; event `tara.link.notification_rule.created/deleted`.
- Recipient references must resolve in the RASA/notification directory in deployment; L4 stores references only, no PII.

## 4. Enqueue and Delivery Flow

1. `OutboxDispatcherHostedService` calls `LinkNotificationService.EnqueueFromOutboxAsync` for each outbox event.
2. Matches enabled rules by environment, tenant scope (`rule.TenantId == null || rule.TenantId == eventTenantId`), and event type or `*`.
3. Deduplicates on `(environmentId, eventId, ruleId, recipientRef)`; applies dedup/cooldown window keyed by `(ruleId, subjectKey)` where subjectKey is linkId/subjectId/environment id; skips duplicates.
4. Inserts `LinkNotifications` rows (`Pending`, max attempts 5, next attempt now).
5. `LinkNotificationHostedService` processes due rows sequentially in scoped context via `ILinkRasaNotificationClient`. On success: `Sent` (real) or `Simulated` (test double), provider/message id, `SentUtc`; on failure: `Retrying` with exponential backoff until max attempts -> `DeadLettered` with `LastError`.
6. History API `GET /link-notifications?status=&ruleId=&page=&pageSize=` (requires `links.integrations.manage`) returns records including status/provider/attempts/lastError; UI `/links/notification-history`.

`EnqueueDirectAsync` exists for internal callers (e.g., scheduled report Rasa channel / automation notifications) using the same queue and provider semantics.

## 5. Lifecycle Automation Events

- `LinkLifecycleAutomationHostedService` runs per environment every `Tara:Link:Automation:WorkerIntervalSeconds` (default 300, min 5s) when `AutomationEnabled`.
- `RunOnceAsync`: disables expired links and emits `tara.link.expired`; emits `tara.link.expiring` once per link/hour (inbox claim) within `ExpiringWindowHours` (default 72); archives expired-after days if `ArchiveExpiredAfterDays>0` and emits `tara.link.archived`; detects policy violations (report count, optional quarantine if `AutoQuarantineViolations=true` -> `tara.link.security.quarantined`); counts inactive links (report-only). No automatic purge is implemented.
- Run-on-demand: `POST /link-enterprise/automation/run` (tenants.manage + AutomationEnabled); inactive list `GET /link-enterprise/inactive-links?days=` (view). API returns counts DTO.

## 6. Scheduled Report Delivery via RASA

Scheduled reports with `Channel="Rasa"` enqueue notifications for configured recipient references through the same notification port. Tests cover scheduled report runs/notifications with test double; real RASA delivery of scheduled reports is Pending.

## 7. Pending Items (Not Complete)

- Real RASA API contract, authentication, endpoint configuration, retry/idempotency key semantics, provider message ids, bounce/webhook status updates.
- Credential/secret management and rotation drill for RASA.
- Real delivery E2E against RASA staging/Production.
- Multi-node notification worker claiming and rate limiting across replicas.
- Notification cleanup/retention policy and PRTG/alert integration.

# Event Catalog - TARA Link L4

> Implementation: `LinkEventCatalog` in `src/Shared/TARA.Contracts/Links/LinkEnterpriseContracts.cs`; producer: existing `LinkOutbox` + `LinkEventEnvelope`; consumers: webhook fan-out and notification enqueue in `OutboxDispatcherHostedService`. Event schema version is carried in `eventVersion` (currently 1). All events use camelCase JSON.

## 1. Envelope

```json
{
  "eventId": "uuid",
  "eventType": "tara.link.created",
  "eventVersion": 1,
  "tenantId": "uuid (Guid.Empty if environment-wide)",
  "environmentId": "uuid",
  "linkId": "uuid|null",
  "occurredUtc": "ISO-8601 UTC",
  "correlationId": "trace/correlation id or null",
  "subjectId": "subject reference or null",
  "data": { }
}
```

Webhook fan-out validates the envelope and redacts sensitive keys recursively before storing/sending. `LinkEventCatalog.IsSupported` accepts listed types and any `tara.link.*` event type (forward-compatible). Webhook subscriptions may use `*` to receive all events.

## 2. Catalog (L4)

| Event type | Producer | Data summary (redacted) |
| --- | --- | --- |
| `tara.link.created` | Existing link service on create | link summary (slug/domain/enabled) |
| `tara.link.updated` | Link service updates, ownership updates | link/ownership summary |
| `tara.link.deleted` | Link soft delete | link summary |
| `tara.link.restored` | Link restore | link summary |
| `tara.link.disabled` / `tara.link.enabled` | Link enable/disable (existing) | link summary |
| `tara.link.snapshot_published` | Catalog/UI entry only; no producer wired in local L4 (Pending integration) | publish summary (proposed) |
| `tara.link.expired` | Lifecycle automation | linkId, slug, expiredUtc |
| `tara.link.expiring` | Lifecycle automation (dedup inbox claimed) | linkId, slug, expiresUtc |
| `tara.link.archived` | Lifecycle automation when archive-after-days configured | linkId, slug |
| `tara.link.security.quarantined` | Lifecycle automation when auto-quarantine enabled | linkId, slug, reason (no secrets) |
| `tara.link.destination.health.unhealthy` / `recovered` | L3 health subsystem (existing events) | destination/link summary |
| `tara.link.usage.limit_reached` | Catalog/UI entry only; no producer wired in local L4 (Pending integration) | link summary (proposed) |
| `tara.link.quota_exceeded` | Enterprise quota hook (e.g. policy conversion visitor rate/quota notice) | quota, limit, current, tenantExternalKey |
| `tara.link.domain_verified` | Domain verification (existing) | domain summary |
| `tara.link.security.abuse_reported` | Security/abuse (existing) | report summary |
| `tara.link.conversion.recorded` | Goal conversion service | conversionId, campaignId, linkId, goalType, attributed, isLate (no visitor key/hash) |
| `tara.link.campaign.started` | Campaign activated | campaignId, name, startUtc, endUtc |
| `tara.link.campaign.ended` | Campaign completed | campaignId, name |
| `tara.link.campaign.created` / `campaign.duplicated` / `campaign.status_changed` / `campaign.links_attached` | Campaign service | campaign/link ids |
| `tara.link.webhook.test` | Webhook test send payload event type | `{ test: true, subscriptionId }` |
| `tara.link.webhook.delivery_failed` | Webhook delivery failure classification | delivery/subscription/status summary |
| `tara.link.webhook.subscription_created` / `subscription_updated` / `subscription_paused` / `subscription_resumed` / `subscription_deleted` / `secret_rotated` / `test_sent` / `delivery_replayed` | Webhook service | subscription/delivery summary (no secret/URL credentials) |
| `tara.link.api_consumer.created` / `updated` / `rotated` / `activated` / `deactivated` / `revoked` | API consumer service | consumerId, name (and scopes/prefix for created/rotated); no raw key/hash |
| `tara.link.enterprise_policy.created` / `updated` / `deleted` | Policy service | policy id/name summary |
| `tara.link.application.created` | Application service | app id/name summary |
| `tara.link.notification_rule.created` / `deleted` | Notification service | rule id/name/event summary |
| `tara.link.scheduled_report.created` / `deleted` | Scheduled report service | report id/name/frequency/scope |
| `tara.link.bulk_job.completed` / `failed` | Catalog/UI entry only; no producer wired in local L4 (Pending integration) | job summary (proposed) |
| `tara.link.import_job.completed` / `export_job.completed` | Notification UI option names only; no producer wired in local L4 (Pending integration) | job summary (proposed) |

Note: `tara.link.security.abuse_reported` is emitted by existing `LinkModerationService`; `tara.link.destination.health.*` by existing `LinkHealthService`. The notification UI event option list includes several forward-compatible names (`tara.link.import_job.completed`, `tara.link.export_job.completed`, etc.). `LinkEventCatalog.IsSupported` accepts any `tara.link.*` type, so subscriptions/rules can be configured for them; only events actually published by implemented producers will fire. Do not claim catalog-only events without a producer are emitted.

## 3. Delivery Guarantees

- Transactional outbox write in the same DbContext transaction as the domain change (existing outbox mechanism).
- Outbox dispatcher polls every 5 seconds (existing service), calls broker publish stub/real abstraction, then webhook fan-out and notification enqueue. Webhook/notification fan-out failures are logged and retried on next outbox attempt; outbox dedup key uses `eventType:eventId` for a 1-minute cooldown in the local logging broker.
- Webhooks: at-least-once, idempotent subscription fan-out (`subscriptionId + eventId` non-replay), delivery worker retries with backoff/circuit breaker/DLQ. Manual replay creates new delivery with same event id.
- Notifications: at-least-once to provider port; dedup on `(ruleId, eventId, recipientRef)` and cooldown window on `(ruleId, subjectKey)`. Provider retries bounded; `Simulated` vs `Sent` distinct.
- No ordering guarantee across events. Consumers must treat event delivery as at-least-once and idempotent.

## 4. Retention / Operations (Pending where noted)

Outbox/delivery/notification table growth is not automatically pruned beyond existing retention patterns; configure retention/monitoring in staging. Real RabbitMQ exchange/topic mapping and broker delivery remain Pending (`LINK-OPS`), local dispatcher uses `LoggingIntegrationBroker` stub.

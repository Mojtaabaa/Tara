# Routing Rules Catalog (L3)

> Declarative, whitelist-only rule engine shared by Management simulator and Data Plane resolver.

## 1. Rule Shape

```json
{
  "name": "Campaign spring on mobile",
  "description": "Optional",
  "priority": 10,
  "isEnabled": true,
  "startUtc": "2026-03-01T00:00:00Z",
  "endUtc": "2026-04-01T00:00:00Z",
  "targetDestinationId": "11111111-1111-1111-1111-111111111111",
  "conditions": {
    "type": "group",
    "groupOperator": "and",
    "not": false,
    "children": [
      { "type": "condition", "field": "utm_campaign", "operator": "equals", "value": "spring" },
      {
        "type": "group",
        "groupOperator": "or",
        "children": [
          { "type": "condition", "field": "device", "operator": "equals", "value": "Mobile" },
          { "type": "condition", "field": "header.x-tara-segment", "operator": "equals", "value": "vip" }
        ]
      }
    ]
  }
}
```

- `type` is `group` or `condition`.
- `groupOperator` is `and` or `or` (default `and` when omitted); `not: true` negates the group result.
- `condition` has `field`, `operator`, optional `value`, `value2`, `values`, `timeZone`.
- Limits (configurable; clamped): max depth default `8` (max 32), max total condition nodes default `64` (max 512); a root can be a single condition or group. A group must contain at least one child.
- Up to 100 rules per link (`LinkRoutingRuleService.MaxRulesPerLink`). Order is `priority` ascending, then deterministic `Id` tie-break. Reorder endpoint renumbers priorities in steps of 10.

## 2. Whitelisted Fields

| Field | Source | Notes |
| --- | --- | --- |
| `country` | GeoIP | ISO country code; null when GeoIP disabled (fail closed no match) |
| `region` | GeoIP/context | Optional region string |
| `language` | `Accept-Language` first value | e.g. `fa-IR` |
| `device` | UA classifier | `Desktop`, `Mobile`, `Tablet`, `Bot`, `Other` |
| `browser` | UA classifier | e.g. `Chrome`, `Edge`, `Firefox`, `Safari` |
| `os` | UA classifier | e.g. `Windows`, `Android`, `iOS`, `Linux`, `macOS` |
| `user_agent` | Raw User-Agent | String comparisons only |
| `ip` | Client IP | IPv4/IPv6; `cidr_match` uses `LinkCidrMatcher` |
| `trusted_network` | `Tara:Link:Routing:TrustedNetworks` | `"true"`/`"false"` |
| `date` | UTC converted to `timeZone` | `yyyy-MM-dd` |
| `time` | UTC converted to `timeZone` | `HH:mm` (24h) |
| `day_of_week` | UTC converted to `timeZone` | English `DayOfWeek` name (`Monday`…) |
| `business_hours` | UTC converted to `timeZone` | `"true"` Monday–Friday 09:00–17:00 local; Saturday/Sunday weekend |
| `referrer_domain` | `Referer` host | Lowercase host without trailing dot |
| `utm_source`, `utm_medium`, `utm_campaign` | Query string | Case-insensitive param name |
| `query.<name>` | Query string | Lowercase param name after prefix; whitelist accepts any query name |
| `header.<name>` | Request headers | **Only** headers in the allowlist (default `x-tara-segment`, `x-tara-cohort`, `accept-language`) |

Unlisted fields are rejected at validation (`400`). A header condition whose header is not allowed produces trace reason `header_not_allowed` and evaluates false (never reads the header).

## 3. Whitelisted Operators

| Operator | Semantics |
| --- | --- |
| `equals`, `not_equals` | Case-insensitive string equality; missing attribute is false for both |
| `contains`, `not_contains` | Case-insensitive substring |
| `starts_with`, `ends_with` | Case-insensitive boundary match |
| `in`, `not_in` | `values` list membership (case-insensitive); 1–100 non-empty values |
| `gt`, `lt` | Numeric comparison (`decimal`, invariant culture) |
| `between` | Inclusive numeric range using `value`/`value2`; for `time` compares `HH:mm` lexicographically (zero-padded) |
| `cidr_match` | IPv4/IPv6 address in CIDR block (`value`); invalid CIDR rejected at validation |
| `exists`, `not_exists` | Attribute presence; the only operators that can match a missing value |

- **Missing attribute rule:** all operators except `not_exists` evaluate false when the attribute is missing/empty; `exists` false; use `not` group around `exists` when a negated presence test is needed.
- **No regex:** `regex_match` and any unknown operator are rejected. No dynamic code/eval/expression compiler exists.
- Validation rejects empty or malformed operators, missing values, invalid list/between/CIDR, unknown timezone IDs, unknown fields, disallowed headers, depth/limit overflow, invalid group operator, empty group children and oversized text values.
- Time conversion uses `TimeZoneInfo` from IANA/Windows IDs; UTC is default when `timeZone` is omitted. DST transitions follow OS timezone rules deterministically (tested with `America/New_York` spring-forward).

## 4. Evaluation Semantics and Trace

- Rules evaluated in order; first enabled in-schedule matching rule with an eligible target wins. A rule matching but targeting a disabled/expired/unhealthy destination is recorded as `target_destination_unavailable` and evaluation continues.
- Rule schedules are UTC intervals: `StartUtc <= now` and `now < EndUtc` (open-ended sides allowed).
- Every evaluated rule produces a `LinkRuleEvaluationDto` (`ruleId`, `ruleName`, `priority`, `scheduleActive`, `matched`, `reason`, `conditions` trace tree). Reasons include `rule_disabled`, `outside_schedule`, `conditions_not_matched`, `target_destination_unavailable`, `matched`.
- Simulator returns these traces and writes nothing to database/outbox/history.
- Proxy traces record rule ID/name in events/traces (`RuleId`, `DecisionReason=rule_match`), never condition values.

## 5. Catalog Examples

| Use case | Condition (summary) | Target |
| --- | --- | --- |
| Campaign landing | `utm_campaign equals spring` AND `device equals Mobile` | Campaign mobile destination |
| VIP segment | `header.x-tara-segment equals vip` OR `query.cohort exists` | VIP destination |
| Language split | `language starts_with fa` | Persian landing |
| Office hours | `business_hours equals true` AND `day_of_week in [Monday..Friday]` (timeZone `Asia/Tehran`) | Support destination |
| Regional | `country in [IR, AE]` AND `ip cidr_match 10.99.0.0/16` (trusted network) | Regional destination |
| Fallback safety | `not (query.ref exists)` | Default destination |

## 6. Security Controls

- AST is validated on create/update and re-validated on snapshot compile; unknown JSON fields ignored by deserialization but not executable.
- Header/query inputs are size-clipped/only allowlisted headers are read; values are never interpolated into URLs except through existing destination URL validation.
- Rule operations require `links.routing.manage`; simulator read requires `links.routing.view`; publish/validate require `links.routing.publish`.
- Tests: `LinkRoutingEngineTests` (operators, groups, NOT, missing attributes, header allowlist, malicious strings, depth/width limits, DST/timezone, ReDoS-free whitelist), `LinkL3ApiTests` (rule CRUD/validation/ETag/reorder/simulator side-effect free), `LinkL3ResolverProxyTests` (allowlisted header + device routing, disallowed header ignored).

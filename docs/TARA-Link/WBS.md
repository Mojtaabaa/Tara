# ساختار شکست کار (WBS) — TARA Link

> نسخه: L0 / 2026-12-27 — برآوردها مقدماتی (نفر-روز) و بدون تعهد زمان‌بندی/ظرفیت. وابستگی‌ها عمدتاً Finish-to-Start هستند.

## خلاصه فازها

| فاز | بسته‌های کاری | برآورد (نفر-روز) | Gate خروج |
| --- | --- | --- | --- |
| L0 | 5 بسته | 3 | تأیید مستندات و تصمیم‌های باز |
| L1 | 7 بسته | 31 | AC-L1-01..20 |
| L2 | 7 بسته | 27 | AC-L2-01..17 |
| L3 | 6 بسته | 29 | AC-L3-01..14 |
| L4 | 7 بسته | 28 | AC-L4-01..14 |
| جمع | — | **118 نفر-روز (مقدماتی)** | — |

## L0 — Discovery & Architecture Design (3d)

| WBS | نام | Backlog | برآورد | وابستگی |
| --- | --- | --- | --- | --- |
| 1.1 | بررسی Repository و ارزیابی ۳۰ قابلیت | LINK-L0-001, 002 | 0.75d | — |
| 1.2 | معماری، ADRها، ERD، API Contract | LINK-L0-003, 004, 005 | 1d | 1.1 |
| 1.3 | Threat Model، Permission Matrix، Integration Design | LINK-L0-006, 007 | 0.5d | 1.2 |
| 1.4 | Test Plan، Acceptance Criteria و Baseline واقعی | LINK-L0-008 | 0.25d | 1.1 |
| 1.5 | Backlog، WBS، Roadmap، Implementation Plan و تأیید | LINK-L0-009, 010 | 0.5d | 1.2..1.4 |

## L1 — URL Shortener MVP (31d)

| WBS | نام | Backlog | برآورد | وابستگی |
| --- | --- | --- | --- | --- |
| 2.1 | پایه: Flag، اسکلت، پروژه `TARA.LinkResolver` | LINK-L1-001 | 1d | Gate L0 |
| 2.2 | داده: Schema `links` و Migration | LINK-L1-002 | 2d | 2.1 |
| 2.3 | قواعد مشترک Slug/URL/Query | LINK-L1-003 | 1.5d | 2.1 |
| 2.4 | دامنه‌ها: CRUD، Default، تأیید TXT/Admin، سلامت/گواهی | LINK-L1-004, 005 | 4d | 2.2, 2.3 |
| 2.5 | لینک‌ها: CRUD، Slug، Idempotency/Concurrency، Lifecycle، Bulk، Category/Tag | LINK-L1-006, 007, 008 | 5d | 2.2, 2.3, 2.4 |
| 2.6 | سیاست Query/مقصد و کامپایلر/LKG لینک | LINK-L1-009, 010 | 4d | 2.5 |
| 2.7 | Data Plane: Resolver، Redirect، صفحات خطا، Readiness | LINK-L1-011, 012 | 4d | 2.6 |
| 2.8 | Analytics پایه و رویداد غیرهمزمان | LINK-L1-013 | 2.5d | 2.7, 2.5 |
| 2.9 | RBAC/Permission/Tenant/Redaction | LINK-L1-014 | 2d | 2.4, 2.5 |
| 2.10 | Frontend: اسکلت، صفحات MVP | LINK-L1-015, 016 | 5.5d | 2.5, 2.9, 2.8 |
| 2.11 | Observability/Health/Metrics | LINK-L1-017 | 1.5d | 2.7, 2.8 |
| 2.12 | مستندات/Deployment و اسکریپت‌ها | LINK-L1-018 | 1.5d | 2.4..2.11 |
| 2.13 | تست‌های L1، رفع Baseline OpenAPI | LINK-L1-019 | 3d | 2.4..2.11 |
| 2.14 | پذیرش، Regression، Performance Smoke، گزارش | LINK-L1-020 | 1d | 2.13 |

**مسیر بحرانی L1:** 2.1 → 2.2 → 2.4 → 2.5 → 2.6 → 2.7 → 2.13 → 2.14.

## L2 — Advanced Link Management (27d)

| WBS | نام | Backlog | برآورد | وابستگی |
| --- | --- | --- | --- | --- |
| 3.1 | تأیید بسته‌ها و تصمیم D-01/D-04/D-06/D-10 | پیش‌نیاز L2 | لحاظ‌شده | Gate L1 |
| 3.2 | QR: تنظیمات/تولید PNG/SVG | LINK-L2-001 | 2d | 3.1 |
| 3.3 | QR: لوگو/Template/Bulk ZIP | LINK-L2-002 | 2d | 3.2 |
| 3.4 | لینک رمزدار + Redis Verifier + صفحه چالش | LINK-L2-003 | 2.5d | 3.1 |
| 3.5 | Single/Limited اتمیک + Reconciliation | LINK-L2-004 | 3d | 3.1, 3.4 |
| 3.6 | کنترل‌های دسترسی L2 (زمان/IP/کشور/دستگاه) | LINK-L2-005 | 2.5d | 3.4 |
| 3.7 | Analytics Pipeline کامل (RabbitMQ/Consumer/DLQ/Retention) | LINK-L2-006 | 3d | 3.1 |
| 3.8 | Analytics Engine/Rollups/Dimensions/P95 | LINK-L2-007 | 3d | 3.7 |
| 3.9 | گزارش/Export CSV/Excel + Dashboard | LINK-L2-008 | 3d | 3.8, 3.1 |
| 3.10 | Bulk/Import/Export Jobs + امنیت Spreadsheet | LINK-L2-009, 010 | 5d | 3.7, 3.8, 3.1 |
| 3.11 | Cache/Performance + Load/Stress/Soak | LINK-L2-011, 012 | 5.5d | 3.7, 3.8 |
| 3.12 | امنیت L2 (Blocklist/Quarantine/Abuse) | LINK-L2-013 | 2d | L1 |
| 3.13 | Frontend L2 | LINK-L2-014 | 2.5d | 3.2..3.12 |
| 3.14 | تست‌ها، پذیرش L2 و گزارش | LINK-L2-015, 016 | 4d | 3.2..3.13 |

## L3 — Smart Link Routing (29d)

| WBS | نام | Backlog | برآورد | وابستگی |
| --- | --- | --- | --- | --- |
| 4.1 | مدل/API چند مقصد | LINK-L3-001 | 2.5d | Gate L2 |
| 4.2 | مدل/API قوانین Declarative | LINK-L3-002 | 2.5d | 4.1 |
| 4.3 | Compiler/Evaluator/الگوریتم‌ها | LINK-L3-003 | 3d | 4.2 |
| 4.4 | Rule Simulator/Preview | LINK-L3-004 | 1.5d | 4.3 |
| 4.5 | A/B Experiment و Conversion | LINK-L3-005 | 3d | 4.3 |
| 4.6 | Health Check امن | LINK-L3-006 | 3d | 4.1 |
| 4.7 | Failover/Fallback/503 | LINK-L3-007 | 1.5d | 4.6 |
| 4.8 | Publish/Rollback/History مسیریابی | LINK-L3-008 | 1.5d | 4.3, 4.7 |
| 4.9 | Routing/Experiment Analytics گزارش | LINK-L3-009 | 1.5d | 4.5, 4.7 |
| 4.10 | Frontend L3 | LINK-L3-010 | 3.5d | 4.1..4.9 |
| 4.11 | Observability/Alert مسیریابی | LINK-L3-011 | 1d | 4.7 |
| 4.12 | تست‌های امنیتی/اختصاصی/آماری L3 | LINK-L3-012, 013 | 3.5d | 4.1..4.11 |
| 4.13 | پذیرش L3 و گزارش | LINK-L3-014 | 1d | 4.12 |

## L4 — Enterprise Link Platform (28d)

| WBS | نام | Backlog | برآورد | وابستگی |
| --- | --- | --- | --- | --- |
| 5.1 | Tenant Policy/Quota/Default/Service Status | LINK-L4-001 | 2.5d | Gate L3 |
| 5.2 | اجرای اتمیک Quota و گزارش مصرف | LINK-L4-002 | 2.5d | 5.1 |
| 5.3 | Event Envelope/Outbox/Inbox/DLQ | LINK-L4-003 | 2.5d | 5.1 |
| 5.4 | Webhook Subscription/Delivery/Signature | LINK-L4-004 | 3.5d | 5.3 |
| 5.5 | API Consumer Management | LINK-L4-005 | 3d | 5.1 |
| 5.6 | Campaign/UTM/Report | LINK-L4-006 | 2d | 5.3, 5.4 |
| 5.7 | Integration Contracts/Mock/SDK | LINK-L4-007 | 2d | 5.3 |
| 5.8 | RASA Adapter/E2E | LINK-L4-008 | 2.5d | 5.5, 5.7 |
| 5.9 | RAAVI/CDN و JAM/LMS/TMS Samples | LINK-L4-009, 010 | 3.5d | 5.7, L3 |
| 5.10 | Frontend L4 + Usage Reports | LINK-L4-011, 012 | 5d | 5.1..5.9 |
| 5.11 | امنیت/تست‌های جامع L4 | LINK-L4-013 | 2.5d | 5.1..5.12 |
| 5.12 | Observability/PRTG/DR/Runbook | LINK-L4-014 | 1.5d | 5.1..5.11 |
| 5.13 | پذیرش L4، E2E واقعی، گزارش نهایی | LINK-L4-015 | 1.5d | 5.11..5.12 |

## وابستگی‌های کلیدی بین‌فازی

```text
L0-Gate
  └─ L1: Flag/Schema/Common → Domains → Links → Snapshot → Resolver → Analytics/RBAC/UI → Tests → L1-Gate
       └─ L2: (Redis/RabbitMQ/package approvals) → QR/Controlled/Analytics/Cache/Bulk → Tests/Soak → L2-Gate
            └─ L3: Destinations → Rules/Compiler/Health → Experiments/UI → Tests → L3-Gate
                 └─ L4: Tenant/Quota/Events/Webhook/Consumers → Integrations → Tests/E2E → L4-Gate
```

## Gateهای تصمیم‌گیری

| Gate | پیش‌نیاز عبور | مسئول تأیید |
| --- | --- | --- |
| Gate L0→L1 | تأیید مستندات L0 و تصمیم‌های D-01..D-09 مرتبط با L1 | مالک محصول/معمار |
| Gate L1→L2 | AC-L1 کامل، Regression سبز، Sign-off امنیتی، تأیید D-01/D-04/D-05/D-06 | مالک محصول/امنیت |
| Gate L2→L3 | AC-L2 کامل، Load/Soak/امنیت، تصمیم بسته/Health | مالک محصول/معمار |
| Gate L3→L4 | AC-L3 کامل، تست آماری/Failover/SSRF | مالک محصول/امنیت |
| Gate L4→Release | AC-L4 کامل، E2E واقعی یا Pending شفاف، DR/امنیت | مالک محصول/عملیات |

## L4 Addendum (2026-12-28) - L4 Work Breakdown Status

| Work Package | Status | Deliverables |
| --- | --- | --- |
| Contracts/entities/migration | Done (local) | `LinkEnterpriseContracts.cs`, `LinkEnterpriseRecords.cs`, `LinkL4` migration `20261228062624_L4_Enterprise`, snapshot |
| Policies/quotas/applications/ownership | Done (local) | `LinkEnterprisePolicyService`, hooks, APIs, UI pages, tests |
| API consumers/middleware | Done (local) | `LinkApiConsumerService`, middleware, APIs, UI, tests, E2E rotation |
| Events/outbox fan-out/webhooks | Done (local); real broker/external Pending | `LinkWebhookService`, `LinkEventCatalog`, outbox integration, workers, UI, tests/E2E loopback |
| Notifications/RASA boundary | Adapter + test double Done; real RASA Pending | `LinkNotificationService`, `ILinkRasaNotificationClient`, rule/history UI, tests/E2E Simulated |
| Campaigns/UTM/conversions | Done (local) | `LinkCampaignService`, APIs, UI pages, tests/E2E |
| Scheduled reports/automation | Done (local); real delivery/DR Pending | `LinkScheduledReportService`, `LinkAutomationService`, workers, UI, tests/E2E |
| Enterprise dashboard/usage | Done (local) | Dashboard/usage/quota APIs, UI, tests/E2E |
| SDKs/developer docs | Done (local build/test); publication Pending | `TARA.Link.Client` + tests, `tara-link-js` + tests, docs/UI page |
| Tests/OpenAPI/security docs | Done (local evidence); independent sign-off Pending | Unit 208, proxy 33+1skip, PoC 3+2skip, L4 E2E 2/2, L1/L2/L3 regression, OpenAPI export, vuln scan, reports |
| Operational validation | Pending | LINK-OPS-001..011, multi-node, DR, staging/load/soak, RASA/RabbitMQ real, key rotation drills |

## RC Addendum (2026-12-28) - RC Work Packages

| RC Package | Status | Evidence |
| --- | --- | --- |
| RC-00 Review plan | Done | `FINAL_REVIEW_PLAN.md` |
| RC-01 Code review | Done | `FINAL_CODE_REVIEW.md` |
| RC-02 Distributed workers | Done local; Staging multi-host Pending | `DISTRIBUTED_WORKERS_VALIDATION.md`; SQL claims/leases/fencing; 2-process lab 9/9 |
| RC-03 Distributed quotas | Done local; Redis/Staging Pending | `DISTRIBUTED_QUOTAS_VALIDATION.md`; SQL applocks; cross-host tests/lab |
| RC-04 Security review | Done local; independent review/real integrations Pending | `FINAL_SECURITY_REVIEW.md` |
| RC-05 E2E regression | Done combined 10/10 | `FINAL_REGRESSION_TEST_REPORT.md` |
| RC-06 Database/migration | Done local; SQL Server 2022/DR Pending | `FINAL_DATABASE_REVIEW.md`; migration `RC_DistributedCoordination` |
| RC-07 Integration lab | Local loopback only; RASA/RabbitMQ/Redis/external Pending | `INTEGRATION_VALIDATION_MATRIX.md` |
| RC-08 SDK validation | Done local | `SDK_VALIDATION_REPORT.md` |
| RC-09 Performance | Local subset measured; 2000 RPS saturation/remaining profiles Pending | `FINAL_PERFORMANCE_ASSESSMENT.md` |
| RC-10 Build quality | Done warnings audit/scans | `FINAL_BUILD_REPORT.md` |
| RC-11 HA validation | Local HA lab 15/15; Staging HA Pending | `FINAL_HA_VALIDATION_REPORT.md` |
| RC-12 Documentation | Done | RC docs + updates |
| RC-13 RC package | Done local prepared | `RELEASE_READINESS_REPORT.md`, package artifacts |
| RC-14 Operational backlog | Preserved/expanded Pending | `PRODUCT_BACKLOG.md` RC ops section |
| RC-15 Acceptance | Development Complete local/Conditional; Production Not Ready | `FINAL_DEVELOPMENT_ACCEPTANCE.md` |
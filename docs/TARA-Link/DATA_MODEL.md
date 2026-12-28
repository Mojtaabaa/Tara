# مدل داده و ERD — TARA Link

> نسخه: L0 / 2026-12-27 — طراحی پیشنهادی (هیچ Migration جدیدی هنوز اعمال نشده است)  
> پایگاه داده: SQL Server 2022، دیتابیس `TARA_DB`، Schema جدید `links`  
> اصول: UTC برای همه زمان‌ها، `uniqueidentifier` برای شناسه‌های دامنه، `rowversion` برای همزمانی، Soft Delete با `DeletedUtc/DeletedBy`، Foreign Key و Index متناسب، عدم ایجاد مجدد جداول موجود (Tenant، Audit، Outbox، User/Role، API Key، Certificate Metadata).

## ۱. نگاشت به مدل موجود

| موجودیت موجود | استفاده در TARA Link | تغییر لازم |
| --- | --- | --- |
| `config.Environments` | محدوده اصلی داده‌های Link | بدون تغییر |
| `gateway.Tenants` | مالکیت داده‌های Link (`TenantId`) | بدون تغییر ساختار؛ فقط FK از جداول `links` |
| `audit.AuditLogs` / `audit.ActivityLogs` | Audit تغییرات و دسترسی‌ها | فقط افزودن Redaction فیلدهای حساس در Middleware موجود |
| `integrations.Outbox` | انتشار رویدادهای `tara.link.*` | توسعه Additive برای Event Envelope/Headers (یا استفاده از Payload استاندارد بدون تغییر جدول) |
| `gateway.ApiKeys` | API Keyهای Gateway | در L4 توسعه Additive برای Scope/Expiry/IP یا جدول مکمل `links.ApiConsumers` |
| `config.ProxyNodes` | Nodeهای Data Plane و ACK | بدون تغییر ساختار؛ ACK برای Snapshotهای حاوی Link |
| `ops.AnalyticsRollups` | Analytics سطح Proxy | دست‌نخورده؛ Analytics Link جداگانه در `links` |

## ۲. ERD منطقی

```mermaid
erDiagram
  Environments ||--o{ LinkDomains : owns
  Tenants ||--o{ LinkDomains : assigned
  LinkDomains ||--o{ Links : hosts
  LinkDomains ||--o{ LinkDomainVerifications : verifies
  Links ||--o{ LinkDestinations : targets
  Links ||--o{ LinkTagMappings : tagged
  LinkTags ||--o{ LinkTagMappings : maps
  LinkCategories ||--o{ Links : categorizes
  Links ||--o| LinkAccessPolicies : secures
  Links ||--o| LinkUsageCounters : counts
  Links ||--o| LinkQrConfigurations : qr
  Links ||--o{ LinkClickEvents : records
  Links ||--o{ LinkDailyStatistics : daily
  Links ||--o{ LinkHourlyStatistics : hourly
  Links ||--o{ LinkDailyBreakdowns : breakdown
  Links ||--o{ LinkRoutingRules : routes
  LinkRoutingRules ||--o{ LinkRuleConditions : conditions
  LinkDestinations ||--o{ LinkDestinationHealth : health
  LinkDestinations ||--o{ LinkDestinationHealthHistory : history
  Links ||--o{ LinkExperiments : experiments
  LinkExperiments ||--o{ LinkExperimentVariants : variants
  LinkExperiments ||--o{ LinkExperimentAssignments : assigns
  Tenants ||--o| LinkTenantPolicies : policy
  Tenants ||--o{ LinkCampaigns : campaigns
  Tenants ||--o{ LinkWebhookSubscriptions : webhooks
  LinkWebhookSubscriptions ||--o{ LinkWebhookDeliveries : delivers
  LinkCampaigns ||--o{ Links : groups
  LinkImportJobs }o--|| Environments : imports
  LinkExportJobs }o--|| Environments : exports
  LinkDomains }o--|| Environments : scoped
  LinkCategories }o--|| Environments : scoped
  LinkTags }o--|| Environments : scoped
  LinkIdempotencyKeys }o--|| Environments : scoped
```

## ۳. جداول Schema `links`

> ستون‌های مشترک همه جداول دامنه: `Id uniqueidentifier PK`، `EnvironmentId uniqueidentifier NOT NULL FK config.Environments`، `TenantId uniqueidentifier NOT NULL FK gateway.Tenants` (برای داده‌های Tenant-scoped)، `CreatedUtc datetime2`، `CreatedBy nvarchar(128)`، `UpdatedUtc datetime2`، `UpdatedBy nvarchar(128)`، `RowVersion rowversion` (در موارد ویرایش‌پذیر).

### ۳.۱ `LinkEnvironmentSettings`

| ستون | نوع | قید/توضیح |
| --- | --- | --- |
| EnvironmentId | uniqueidentifier PK/FK | یک ردیف per Environment |
| SlugDefaultLength / SlugMinLength / SlugMaxLength | int | CHECK: Min ≥ 3، Default بین Min و Max، Max ≤ 64 |
| ReservedSlugsJson | nvarchar(max) | آرایه JSON؛ پیش‌فرض Config + قابل ویرایش Admin |
| DefaultRedirectStatus | smallint | 302/301/303/307/308 با CHECK |
| ExpiredStatusCode | smallint | 410 یا 404 |
| AnalyticsRawRetentionDays | int | پیش‌فرض 30 |
| RateLimitPerMinute | int | پیش‌فرض 600 |
| UpdatedUtc / RowVersion | | همزمانی تنظیمات |

### ۳.۲ `LinkDomains`

| ستون | نوع | قید/توضیح |
| --- | --- | --- |
| Id | uniqueidentifier PK | |
| EnvironmentId / TenantId | uniqueidentifier FK | FK مرکب/اعتبارسنجی Transactional برای هم‌محیطی بودن Tenant |
| Host | nvarchar(253) | نرمال‌شده Lowercase/Punycode؛ `UQ(EnvironmentId, Host) WHERE DeletedUtc IS NULL` |
| IsDefault | bit | حداکثر یک Default در Environment: Filtered Unique `(EnvironmentId) WHERE IsDefault=1 AND DeletedUtc IS NULL` |
| IsDefaultForTenant | bit | Filtered Unique `(EnvironmentId, TenantId) WHERE IsDefaultForTenant=1 AND DeletedUtc IS NULL` |
| Enabled | bit | |
| VerificationStatus | nvarchar(24) | `PendingVerification`, `Verified`, `Rejected`, `Expired` |
| VerificationMethod | nvarchar(24) | `DnsTxt`, `AdminApproval` |
| CertificateThumbprint | nvarchar(128) nullable | فقط متادیتا؛ Private Key در Windows Certificate Store |
| CertificateExpiresUtc | datetime2 nullable | نمایش/هشدار |
| DnsStatus | nvarchar(24) | `Unknown`, `Ok`, `Mismatch`, `Error` |
| LastDnsCheckedUtc | datetime2 nullable | |
| HealthStatus | nvarchar(16) | `Unknown`, `Healthy`, `Degraded`, `Unhealthy` |
| RedirectStatusCodeOverride | smallint nullable | 410/404 override |
| RateLimitPerMinute | int nullable | override دامنه |
| DeletedUtc / DeletedBy | | Soft Delete |
| RowVersion | rowversion | |

Indexها: `UQ(EnvironmentId, Host)`، Index روی `(EnvironmentId, TenantId, Enabled)`، `(Enabled, VerificationStatus)`.

### ۳.۳ `LinkDomainVerifications`

| ستون | نوع | توضیح |
| --- | --- | --- |
| Id | uniqueidentifier PK | |
| DomainId | uniqueidentifier FK LinkDomains | Cascade Delete ممنوع؛ Restrict/Soft |
| Method | nvarchar(24) | `DnsTxt`, `AdminApproval` |
| ChallengeToken | nvarchar(128) | مقدار رکورد TXT (غیر Secret؛ برای نمایش به Admin) |
| RecordName | nvarchar(253) | مثلاً `_tara-link.{host}` |
| Status | nvarchar(16) | `Pending`, `Verified`, `Failed`, `Expired` |
| AttemptedUtc / VerifiedUtc | datetime2 | |
| VerifiedBy | nvarchar(128) nullable | برای AdminApproval یا Actor |
| Evidence | nvarchar(1000) nullable | مقدار مشاهده‌شده TXT یا یادداشت تأیید (Redact شود) |
| ExpiresUtc | datetime2 nullable | برای Challenge |
| CreatedUtc | datetime2 | |

Index: `(DomainId, Status, ExpiresUtc)`.

### ۳.۴ `Links`

| ستون | نوع | قید/توضیح |
| --- | --- | --- |
| Id | uniqueidentifier PK | |
| EnvironmentId / TenantId | uniqueidentifier FK | |
| DomainId | uniqueidentifier FK LinkDomains | Domain باید هم‌Environment/Tenant باشد |
| Slug | nvarchar(64) | نرمال‌شده Lowercase (Case-Insensitive) |
| Title | nvarchar(256) | |
| Description | nvarchar(2000) nullable | |
| CategoryId | uniqueidentifier nullable FK LinkCategories | |
| CampaignId | uniqueidentifier nullable FK LinkCampaigns | L4 |
| PrimaryDestinationId | uniqueidentifier nullable | FK منطقی به LinkDestinations (یا از IsPrimary خوانده می‌شود) |
| RedirectType | smallint | 302 پیش‌فرض؛ 301/303/307/308 |
| IsPermanent | bit | فقط با Policy و تأیید؛ شرط 301/308 |
| IsEnabled | bit | وضعیت عملیاتی |
| ValidFromUtc / ValidUntilUtc | datetime2 nullable | CHECK Until > From |
| TotalClicks | bigint | شمارنده تجمیعی Eventual از Ingestion (فقط نمایش سریع؛ منبع حقیقت رویدادها) |
| LastAccessedUtc | datetime2 nullable | به‌روزرسانی دوره‌ای |
| DeletedUtc / DeletedBy | | Soft Delete |
| CreatedUtc / CreatedBy / UpdatedUtc / UpdatedBy | | |
| RowVersion | rowversion | |

Constraints/Indexها:
- `UQ(DomainId, Slug)` روی همه ردیف‌ها (Tombstone تا Purge) — `Slug` نرمال‌شده.
- `IX(EnvironmentId, TenantId, IsEnabled, DeletedUtc)`.
- `IX(DomainId, DeletedUtc)`, `IX(CategoryId)`, `IX(CampaignId)`, `IX(ValidUntilUtc)`, `IX(Title)` (یا Full-Text در صورت نیاز آینده).

### ۳.۵ `LinkDestinations`

| ستون | نوع | توضیح |
| --- | --- | --- |
| Id | uniqueidentifier PK | |
| LinkId | uniqueidentifier FK Links | |
| Url | nvarchar(2048) | URI نرمال‌شده HTTP/HTTPS |
| Label | nvarchar(128) nullable | |
| Priority | int | اولویت انتخاب (L3) |
| Weight | int | 1..100 (L3) |
| IsPrimary | bit | حداکثر یک Primary per Link |
| IsEnabled | bit | |
| ValidFromUtc / ValidUntilUtc | datetime2 nullable | زمان‌بندی مقصد (L3) |
| HealthPolicy | nvarchar(32) nullable | `None`, `Passive`, `Active` (L3) |
| QueryPolicyJson | nvarchar(max) nullable | سیاست Query/UTM/Fixed (L1 می‌تواند روی Link یا Destination باشد) |
| CreatedUtc / CreatedBy / UpdatedUtc / UpdatedBy | | |
| RowVersion | rowversion | |

Index: `UQ(LinkId, Id)`، Filtered Unique `(LinkId) WHERE IsPrimary=1`، `IX(LinkId, IsEnabled, Priority)`.

### ۳.۶ `LinkCategories`

| ستون | نوع | توضیح |
| --- | --- | --- |
| Id | uniqueidentifier PK | |
| EnvironmentId / TenantId | | |
| Name | nvarchar(128) | |
| NormalizedName | nvarchar(128) | Unique per Environment/Tenant (Filtered Not Deleted) |
| Description | nvarchar(512) nullable | |
| SortOrder | int | |
| IsActive | bit | |
| DeletedUtc / DeletedBy | | Soft Delete |
| CreatedUtc / UpdatedUtc / RowVersion | | |

### ۳.۷ `LinkTags` و `LinkTagMappings`

- `LinkTags`: `Id`, `EnvironmentId`, `TenantId`, `Name nvarchar(64)`, `NormalizedName`, `Color nvarchar(16) nullable`, `CreatedUtc`; Unique `(EnvironmentId, TenantId, NormalizedName)`.
- `LinkTagMappings`: `LinkId`, `TagId` (PK مرکب، FK Cascade/NoAction مناسب با Soft Delete لینک؛ حذف Tag در صورت استفاده محدود شود).

### ۳.۸ `LinkAccessPolicies`

| ستون | نوع | توضیح |
| --- | --- | --- |
| Id | uniqueidentifier PK | |
| LinkId | uniqueidentifier unique FK | یک Policy per Link |
| PasswordHash | varbinary(256) nullable | PBKDF2/Argon2؛ **هرگز Plain Text**؛ در Snapshot نیست |
| PasswordSalt | varbinary(64) nullable | |
| PasswordAlgorithm | nvarchar(16) nullable | `PBKDF2-SHA256` / `Argon2id` (در صورت تأیید) |
| PasswordIterations | int nullable | |
| SingleUse | bit | |
| MaxUses | int nullable | CHECK > 0 |
| TimeWindowDaysJson | nvarchar(64) nullable | روزهای هفته مجاز |
| DailyStartMinuteUtc / DailyEndMinuteUtc | int nullable | بازه زمانی مجاز |
| AllowedIpCidrsJson / DeniedIpCidrsJson | nvarchar(max) | CIDR معتبر |
| AllowedCountriesJson | nvarchar(256) nullable | ISO-2؛ تقریبی |
| AllowedDevicesJson / AllowedBrowsersJson | nvarchar(256) nullable | |
| RequireConfirmation | bit | پیش‌فرض برای حساس‌ها true |
| RowVersion | rowversion | |

### ۳.۹ `LinkUsageCounters`

| ستون | نوع | توضیح |
| --- | --- | --- |
| LinkId | uniqueidentifier PK/FK | |
| LimitKind | nvarchar(16) | `SingleUse`, `MaxUses` |
| LimitValue | int nullable | |
| ConsumedCount | int | مقدار مرجع پایدار (Reconciliation با Redis) |
| LastConsumedUtc | datetime2 nullable | |
| LastEventId | uniqueidentifier nullable | برای Idempotency مصرف |
| UpdatedUtc | datetime2 | |
| RowVersion | rowversion | |

توضیح: شمارش لحظه‌ای مصرف در Redis انجام می‌شود (`ADR-LINK-05`)؛ این جدول مرجع بازیابی/گزارش است و در نبود Redis لینک Fail-Closed می‌شود.

### ۳.۱۰ `LinkClickEvents`

| ستون | نوع | توضیح |
| --- | --- | --- |
| EventId | uniqueidentifier PK | Idempotency/Dedup |
| EnvironmentId / TenantId | uniqueidentifier | |
| LinkId | uniqueidentifier nullable FK Links | برای Invalid Slug/Slug ناموجود null |
| DomainId | uniqueidentifier nullable | |
| OccurredUtc | datetime2 | زمان رخداد در Data Plane |
| ReceivedUtc | datetime2 | زمان دریافت در Control Plane |
| Outcome | nvarchar(32) | `Redirected`, `NotFound`, `Disabled`, `Expired`, `RateLimited`, `Blocked`, `PasswordRequired`, `UsageLimitReached`, `MethodNotAllowed`, `Error` |
| RedirectStatus | smallint nullable | 301/302/303/307/308 |
| ResolutionMs | int | زمان پردازش Resolver |
| VisitorKey | char(64) nullable | HMAC روزانه (نه IP خام) |
| CountryCode | char(2) nullable | تقریبی |
| DeviceType | nvarchar(16) nullable | Desktop/Mobile/Tablet/Bot/Unknown |
| Browser / Os | nvarchar(64) nullable | تقریبی از UA |
| ReferrerHost | nvarchar(256) nullable | فقط Host؛ Query/Path حذف |
| UtmSource / UtmMedium / UtmCampaign | nvarchar(128) nullable | فقط مقادیر مجاز/غیرحساس |
| IsBot | bit | تقریبی |
| ExperimentVariantId | uniqueidentifier nullable | L3 |
| DestinationId | uniqueidentifier nullable | L3 |
| CreatedUtc | datetime2 | زمان درج |

Index: `IX(EnvironmentId, OccurredUtc)`, `IX(LinkId, OccurredUtc)`, `IX(TenantId, OccurredUtc)`. Retention پیش‌فرض ۳۰ روز (Job پاک‌سازی). در صورت حجم بالا Partitioning بر اساس ماه روی `OccurredUtc` (فقط پس از اثبات ضرورت با Benchmark؛ L2).

### ۳.۱۱ `LinkDailyStatistics` و `LinkHourlyStatistics` و `LinkDailyBreakdowns`

- `LinkDailyStatistics`: `Id bigint IDENTITY PK`, `EnvironmentId`, `TenantId`, `LinkId`, `DateUtc date`, `Clicks`, `UniqueVisitorsApprox`, `RedirectSuccess`, `RedirectFailure`, `ExpiredRequests`, `DisabledRequests`, `InvalidSlugRequests`, `BotClicks`, `AvgResolutionMs`, `P95ResolutionMs`, `P99ResolutionMs`; Unique `(LinkId, DateUtc)`, Index `(EnvironmentId, DateUtc)`, `(TenantId, DateUtc)`.
- `LinkHourlyStatistics`: همان + `HourUtc datetime2` (شروع ساعت UTC)؛ Unique `(LinkId, HourUtc)`؛ Retention کوتاه‌تر (پیش‌فرض ۹۰ روز).
- `LinkDailyBreakdowns`: `Id bigint IDENTITY PK`, `LinkId`, `DateUtc`, `DimensionType nvarchar(24)` (`Domain`, `Category`, `Country`, `Browser`, `Os`, `Device`, `Referrer`, `UtmSource`, `UtmMedium`, `UtmCampaign`), `DimensionValue nvarchar(128)`, `Clicks`, `UniqueVisitorsApprox`; Unique `(LinkId, DateUtc, DimensionType, DimensionValue)`.

توضیح: تجمیع‌های Tenant/Category/Domain از این جداول و `Links` محاسبه می‌شوند؛ در صورت نیاز Performance، جدول‌های Rollup Tenant اضافه می‌شود.

### ۳.۱۲ `LinkQrConfigurations`

| ستون | نوع | توضیح |
| --- | --- | --- |
| Id | uniqueidentifier PK | |
| LinkId | uniqueidentifier unique FK | |
| SizePx | int | CHECK 64..2048 |
| Margin | int | CHECK 0..16 |
| EccLevel | char(1) | `L`,`M`,`Q`,`H` |
| ForegroundColor / BackgroundColor | char(7) | Hex `#RRGGBB` |
| TransparentBackground | bit | |
| LogoReference | nvarchar(256) nullable | ارجاع به فایل/Media امن؛ محتوای Base64 در DB ذخیره نشود |
| TemplateKey | nvarchar(64) nullable | |
| UpdatedUtc / RowVersion | | |

QR همیشه URL کوتاه را Encode می‌کند؛ خروجی PNG/SVG درخواستی تولید می‌شود (Cache کوتاه اختیاری)؛ تغییر مقصد لینک QR را تغییر نمی‌دهد.

### ۳.۱۳ `LinkRoutingRules` و `LinkRuleConditions`

- `LinkRoutingRules`: `Id`, `LinkId`, `EnvironmentId`, `TenantId`, `Name nvarchar(128)`, `Priority int`, `Enabled bit`, `StartUtc/EndUtc nullable`, `ConditionJson nvarchar(max)` (AST معتبر و Schema-Validated), `TargetDestinationId uniqueidentifier FK LinkDestinations nullable`, `CreatedUtc/UpdatedUtc/RowVersion`. Unique `(LinkId, Name)` (Filtered Not Deleted).
- `LinkRuleConditions`: نمای نرمال‌شده اختیاری برای Audit/Query: `Id`, `RuleId`, `GroupKey nvarchar(64)`, `ParentGroupKey nvarchar(64) nullable`, `LogicalOperator nvarchar(8)` (`And`/`Or`/`Not`), `Field nvarchar(32)`, `Operator nvarchar(32)`, `ValueJson nvarchar(max)`, `SortOrder int`. **منبع حقیقت ارزیابی `ConditionJson` است** و این جدول فقط برای Query/Audit/UI همگام نگه داشته می‌شود (یا در L3 طبق تصمیم نهایی حذف/جایگزین می‌شود؛ تغییر ساختار پیش از L3 قابل بازبینی است).

Fields مجاز L3: `Country`, `Region`, `Browser`, `Os`, `DeviceType`, `Language`, `UserAgent`, `Ip`, `DayOfWeek`, `DateTime`, `Campaign`, `UtmSource`, `UtmMedium`, `UtmCampaign`, `QueryParam`, `ReferrerHost`, `Header` (فقط Headerهای Allowlist). Operatorها: `Equals`, `NotEquals`, `In`, `NotIn`, `Contains`, `StartsWith`, `EndsWith`, `CidrMatch`, `Gte`, `Lte`, `Between`, `Exists`, `Regex` (فقط با Timeout/طول محدود یا حذف در صورت عدم نیاز). بدون Dynamic Code.

### ۳.۱۴ `LinkExperiments`، `LinkExperimentVariants`، `LinkExperimentAssignments`

- `LinkExperiments`: `Id`, `EnvironmentId`, `TenantId`, `LinkId`, `Name`, `Status` (`Draft`,`Running`,`Paused`,`Completed`,`Archived`), `SelectionPolicy` (`WeightedRandom`,`StickyHash`), `StartUtc/EndUtc`, `WinnerVariantId nullable`, `CreatedUtc/UpdatedUtc/RowVersion`, `RollbackVariantId nullable`.
- `LinkExperimentVariants`: `Id`, `ExperimentId`, `Name`, `DestinationId FK LinkDestinations`, `Weight int (0..100)`, `IsControl bit`, `Enabled bit`; CHECK مجموع وزن > 0 در Publish Validation.
- `LinkExperimentAssignments`: `ExperimentId`, `VisitorKeyHash char(64)`, `VariantId`, `AssignedUtc`; PK `(ExperimentId, VisitorKeyHash)`؛ TTL/پاک‌سازی دوره‌ای؛ فقط برای Assignment پایدار و با رعایت حریم خصوصی (Hash با Salt چرخشی؛ در صورت چرخش Salt Assignment بازنشانی می‌شود یا Salt Experiment جدا نگه داشته می‌شود).

### ۳.۱۵ `LinkDestinationHealth` و `LinkDestinationHealthHistory`

- `LinkDestinationHealth`: PK `(DestinationId, NodeId)` یا یک ردیف تجمیعی + per-node؛ پیشنهاد مثل `ops.NodeDestinationHealth`: `(DestinationId, NodeId)`، `Status`, `ConsecutiveFailures`, `ConsecutiveSuccesses`, `LastProbeUtc`, `LastSuccessUtc`, `LastFailureUtc`, `LastStatusCode int?`, `LastLatencyMs int?`, `LastErrorCode nvarchar(64)?`, `UpdatedUtc`.
- `LinkDestinationHealthHistory`: `Id bigint IDENTITY`, `DestinationId`, `NodeId nullable`, `FromStatus`, `ToStatus`, `Reason nvarchar(64)`, `AtUtc`.

### ۳.۱۶ `LinkTenantPolicies`

| ستون | نوع | توضیح |
| --- | --- | --- |
| Id | uniqueidentifier PK | |
| EnvironmentId / TenantId | unique | یک Policy per Tenant |
| ServiceEnabled | bit | |
| DefaultDomainId | uniqueidentifier nullable FK LinkDomains | |
| DefaultExpirationDays | int nullable | |
| MaxLinks | int nullable | Quota |
| MaxLinksPerMinute | int nullable | Quota ساخت |
| ApiRequestsPerMinute | int nullable | Quota API |
| AnalyticsEventsPerDay | bigint nullable | Quota Analytics |
| AnalyticsRetentionDays | int nullable | |
| AllowedDestinationDomainsJson | nvarchar(max) nullable | برای لینک داخلی/سازمانی |
| AllowedPrivateCidrsJson | nvarchar(max) nullable | نیازمند تأیید |
| DefaultRedirectStatus | smallint nullable | |
| ReservedSlugsJson | nvarchar(max) nullable | افزودنی per Tenant |
| BlockedDomainsJson | nvarchar(max) nullable | Domain Blocklist |
| UpdatedUtc / RowVersion | | |

### ۳.۱۷ `LinkWebhookSubscriptions` و `LinkWebhookDeliveries`

- `LinkWebhookSubscriptions`: `Id`, `EnvironmentId`, `TenantId`, `Name`, `TargetUrl nvarchar(2048)`, `EventsJson nvarchar(max)`, `SecretReference nvarchar(512)` (ارجاع به Secret Store/Data Protection؛ Secret خام در DB نه)، `Enabled bit`, `MaxRetries int`, `TimeoutSeconds int`, `CreatedUtc/UpdatedUtc/RowVersion`؛ `IX(EnvironmentId, TenantId, Enabled)`.
- `LinkWebhookDeliveries`: `Id`, `SubscriptionId`, `EventId uniqueidentifier`, `EventType nvarchar(64)`, `PayloadJson nvarchar(max)` (بدون Secret/Query حساس)، `Status nvarchar(16)` (`Pending`,`Succeeded`,`Failed`,`DeadLetter`), `Attempts int`, `NextAttemptUtc`, `LastAttemptUtc`, `LastStatusCode int?`, `LastError nvarchar(512)?`, `CreatedUtc`, `CompletedUtc?`; Unique `(SubscriptionId, EventId)`؛ Index `(Status, NextAttemptUtc)`.

### ۳.۱۸ `LinkImportJobs` و `LinkExportJobs`

- `LinkImportJobs`: `Id`, `EnvironmentId`, `TenantId`, `IdempotencyKey nvarchar(128)`, `FileName nvarchar(256)`, `TemplateType nvarchar(32)`, `Status` (`Queued`,`Validating`,`Running`,`Completed`,`Failed`,`Cancelled`), `DuplicatePolicy nvarchar(16)`, `TotalRows`, `ProcessedRows`, `SucceededRows`, `FailedRows`, `PreviewJson nvarchar(max) nullable`, `ErrorReportJson nvarchar(max) nullable`, `SourceFileReference nvarchar(512)` (فایل موقت با Retention کوتاه، نه محتوا در DB), `RequestedBy`, `CreatedUtc`, `StartedUtc?`, `CompletedUtc?`, `CancelRequested bit`.
- `LinkExportJobs`: `Id`, `EnvironmentId`, `TenantId`, `IdempotencyKey`, `Status`, `Format` (`Csv`,`Xlsx`), `FilterJson`, `TotalRows`, `ResultFileReference nvarchar(512)`, `Error nvarchar(512)?`, `RequestedBy`, `CreatedUtc`, `CompletedUtc?`, `ExpiresUtc`.

### ۳.۱۹ `LinkCampaigns`

`Id`, `EnvironmentId`, `TenantId`, `Name nvarchar(128)`, `Owner nvarchar(128)`, `Description nvarchar(512)?`, `StartUtc/EndUtc nullable`, `Status nvarchar(16)`, `UtmDefaultsJson nvarchar(max)?`, `CreatedUtc/UpdatedUtc/RowVersion`; Unique `(EnvironmentId, TenantId, Name)`.

### ۳.۲۰ `LinkIdempotencyKeys`

| ستون | نوع | توضیح |
| --- | --- | --- |
| Id | uniqueidentifier PK | |
| EnvironmentId | uniqueidentifier | |
| Scope | nvarchar(64) | Actor + Action/Endpoint |
| Key | nvarchar(128) | مقدار هدر `Idempotency-Key` |
| RequestHash | char(64) | SHA-256 بدنه Canonical |
| StatusCode | int | پاسخ اولیه |
| ResponseJson | nvarchar(max) | پاسخ ذخیره‌شده برای Replay |
| CreatedUtc / ExpiresUtc | datetime2 | پاک‌سازی بعد از ۲۴ ساعت |

Unique `(EnvironmentId, Scope, Key)`.

### ۳.۲۱ `LinkApiConsumers` (L4)

`Id`, `EnvironmentId`, `TenantId nullable`, `Name`, `KeyPrefix nvarchar(12)`, `KeyHash char(64)`, `ScopesJson nvarchar(max)`, `ExpiresUtc nullable`, `AllowedIpCidrsJson nullable`, `RevokedUtc nullable`, `LastUsedUtc nullable`, `CreatedBy`, `CreatedUtc`, `RotatedFromId nullable`, `RowVersion`; Unique `(KeyHash)` و Index `(EnvironmentId, TenantId)`.

## ۴. قواعد داده و یکپارچگی

- **Environment/Tenant هم‌خوان:** FKهای ساده Cross-Environment را تضمین نمی‌کنند؛ Validation در Application + در صورت امکان FK مرکب (`(EnvironmentId, TenantId)`) روی `Tenants` (نیازمند Unique Index روی `gateway.Tenants(EnvironmentId, Id)` که Additive است). حذف Environment در صورت وجود داده Link باید `409` شود (Dependency Counts توسعه یابد).
- **زمان:** همه زمان‌ها UTC (`datetime2`)، نمایش محلی/شمسی در UI با `useTaraLocaleFormat`.
- **Soft Delete:** حذف فیزیکی لینک/دامنه/دسته در API ممنوع؛ Job Retention/Purge فقط طبق سیاست و با Audit.
- **Tombstone Slug:** رکورد حذف‌شده تا Purge باقی می‌ماند؛ Unique Index روی Slug مانع استفاده مجدد فوری می‌شود.
- **RowVersion:** در API به‌صورت ETag opaque/Hash Base64 ارائه و با `If-Match` بررسی می‌شود؛ خطای همزمانی `412`.
- **Snapshot و Secrets:** داده‌های Snapshot فقط فیلدهای لازم Resolver را دارد؛ `PasswordHash`، `SecretReference`، `AllowedIpCidrs` حساس؟ (CIDR سیاست امنیتی است و باید در Snapshot باشد)، Secret Webhook و Token هرگز در Snapshot نیستند.
- **Retention:** `LinkClickEvents` 30 روز، `LinkHourlyStatistics` 90 روز، `LinkDailyStatistics/Breakdowns` 13 ماه (قابل تنظیم)، `LinkIdempotencyKeys` 24 ساعت، فایل‌های موقت Import/Export کوتاه‌مدت، `LinkExperimentAssignments` دوره Experiment + TTL.
- **Partitioning:** پیشنهاد Partitioning ماهانه روی `LinkClickEvents.OccurredUtc` فقط پس از Benchmark و اثبات حجم؛ در L2 ابتدا Index و Retention کافی است.
- **Migration:** Migration جدید فقط Additive (ایجاد Schema و جداول)؛ هیچ تغییر مخرب روی جداول موجود. Rollback برنامه: Feature Flag خاموش + نگه‌داشتن جداول (Down migration فقط در محیط Test، نه Production).

## ۵. تخمین رشد داده

- فرض ۱٬۰۰۰ لینک فعال، ۱۰۰ درخواست/ثانیه در اوج ۸ ساعته و ۲۰٪ میانگین روزانه → حدود ۸.۶ میلیون رویداد در روز؛ هر ردیف `LinkClickEvents` حدود ۳۰۰-۵۰۰ بایت → ۳-۴ GB در روز خام؛ با Retention 30 روز حدود ۱۰۰ GB. بنابراین:
  - در L2 ذخیره Raw Events باید قابل خاموش‌سازی/نمونه‌گیری/تجمیع در حافظه یا فقط ذخیره رویدادهای غیرعادی باشد؛ پیشنهاد: رویدادهای موفق را در Consumer به Rollup تبدیل و Raw را فقط برای خطاها/نمونه نگه داریم یا Retention Raw را کوتاه‌تر (۷ روز) کنیم. تصمیم نهایی در L2 با Benchmark و تأیید مالک داده (`D-10`).
  - ایندکس‌های اضافی روی `LinkClickEvents` باید حداقلی باشند؛ Partitioning در صورت عبور از آستانه حجم/زمان Query.

## L2 Data Model Addendum (2026-12-28)

New/changed SQL schema (additive migrations `20261227201046_L2_LinkAdvancedFeatures` and `20261227202823_L2_LinkModeration`):

- `links.Links`: password hash/epoch, usage limit/used count, access policy JSON, rate limit policy flags, quarantine fields.
- `links.EnvironmentSettings`: `AnalyticsAggregateRetentionMonths` (default/backfilled 24); raw default 90.
- `links.ClickEvents`: device/browser/OS/country/UTM fields + index.
- New tables: `UsageConsumptions`, `QrTemplates`, `Jobs`, `HourlyStatistics`, `DailyStatistics`, `DimensionStatistics`, `AnalyticsRollupStates`, `AnalyticsDeadLetters`, `BlocklistEntries`, `AbuseReports`.
- Password hash never in snapshots/exports; usage consumption idempotency key unique per environment; all indexes designed for rollup/retention/query paths.

## L3 Data Model Addendum (2026-12-28)

Additive EF migration: `20261228041907_L3_SmartRouting` (SQL Server backup before apply; tables/columns only, no destructive changes).

- **Extended `links.Destinations`:** `Name`, `Description`, `IsDefault`, `IsFallback`, `HealthCheckPolicyId`, `TagsJson nvarchar(2000)`, `MetadataJson nvarchar(4000)`; existing L1 columns (`Label`, `IsPrimary`, `Priority`, `Weight`, `IsEnabled`, validity window, `RowVersion`) retained. Index `(LinkId, IsEnabled, Priority)`.
- **Extended `links.Links`:** routing policy fields `RoutingAlgorithm` (default `Priority`), `RoutingHealthAware`, `RoutingRequireHealthy`, `ManualDestinationId`.
- **Extended `links.ClickEvents`:** nullable routing/trace columns `DestinationId`, `RuleId`, `ExperimentId`, `VariantId`, `DecisionReason nvarchar(64)`, `PolicyVersion int`, `CorrelationId nvarchar(128)`; no new hot-path table writes.
- **New tables (schema `links`):**
  - `RoutingRules`: Id, EnvironmentId, TenantId, LinkId FK cascade, Name, Description, Priority, IsEnabled, StartUtc/EndUtc, ConditionsJson, TargetDestinationId, audit fields, RowVersion; indexes `(LinkId, Priority)`, `(EnvironmentId, LinkId)`.
  - `Experiments`: Id, EnvironmentId, TenantId, LinkId FK cascade, Name (unique per link enforced in service/conflict), Description, Status, Metric, StartUtc/EndUtc, WinnerVariantId, Salt, audit fields, RowVersion; index `(LinkId, Status)`.
  - `ExperimentVariants`: Id, ExperimentId FK cascade, Name, DestinationId, Weight, IsControl, IsEnabled.
  - `ConversionEvents`: Id, EnvironmentId, TenantId, LinkId, ExperimentId, VariantId, EventName, VisitorKeyHash, Value, IdempotencyKey, OccurredUtc, ReceivedUtc; index `(EnvironmentId, IdempotencyKey)` (idempotent per environment; raw visitor key never stored).
  - `HealthCheckPolicies`: Id, EnvironmentId, TenantId nullable, Name, Enabled, Method, HealthCheckPath, TimeoutMs, IntervalSeconds, ExpectedStatusCodesJson, FailureThreshold, RecoveryThreshold, CooldownSeconds, MaxResponseSizeBytes, AllowPrivateNetwork, AllowedPrivateHostsJson, DegradedLatencyMs, FollowRedirects, MaxRedirects, audit fields, RowVersion; index `(EnvironmentId, Name)`.
  - `DestinationHealth`: PK DestinationId, Status, ConsecutiveFailures/Successes, LastCheckedUtc/LastSuccessUtc/LastFailureUtc, LastLatencyMs, LastError, NextProbeUtc, UpdatedUtc, LastCheckManual; index `(Status, NextProbeUtc)`.
  - `DestinationHealthHistory`: Id, DestinationId, Status, PreviousStatus, CheckedUtc, LatencyMs, Error, Source; index `(DestinationId, CheckedUtc)`.
  - `RoutingHistory`: Id, EnvironmentId, TenantId nullable, LinkId nullable, EntityType, EntityId nullable, Action, Actor, CreatedUtc, Summary nvarchar(1000); index for environment/link history queries.
- **Integrity/retention:** all routing entities scoped by environment/tenant; destination deletion rejected while referenced by rule/variant or when last destination; experiments/conversion records retained with link lifecycle; ClickEvents retention/rollups continue to apply (routing trace columns inherit ClickEvents retention); secrets/raw visitor keys never stored. Rollback: disable feature flags + keep additive schema (Down migration only in test environments).

## L4 Addendum (2026-12-28) - L4 Tables and Columns

Additive migration `20261228062624_L4_Enterprise` (+ Designer + model snapshot). New tables/entities:
- `LinkEnterprisePolicies` (`LinkEnterprisePolicyRecord`) - env/tenant policy fields, allow/block lists, audit/RowVersion.
- `LinkApplications` (`LinkApplicationRecord`) - application name/external key/owner/default domain/policy, tenant/env, audit/RowVersion.
- `LinkApiConsumers`, `LinkApiConsumerUsage` - scoped consumer credential hash/prefix/scopes/CIDRs/status/expiry/revocation/totals + hourly usage buckets.
- `LinkWebhookSubscriptions`, `LinkWebhookDeliveries` - subscription metadata/encrypted secret/status/limits; delivery payload/status/attempts/error/replay link/NextAttemptUtc.
- `LinkCampaigns`, `LinkGoalConversions` - campaign lifecycle/default UTM; conversion goal/value/visitor hash/external/idempotency/attribution/late/occurred/received.
- `LinkNotificationRules`, `LinkNotifications` - rule event/channel/severity/recipients/template/dedup/cooldown; notification subject/body summary/status/provider/attempts/error.
- `LinkScheduledReports`, `LinkScheduledReportRuns` - schedule/timezone/scope/format/channel/recipients/next/last status; run content/content bytes/status/rows/file/error.
- `LinkEnterpriseQuotaCounters` (`LinkQuotaCounterRecord`) and `LinkEventInbox` (`LinkEventInboxRecord`) - process counters and dedupe inbox claims.

Additive columns on `links.Links`: `ApplicationId` (nullable FK/index), `Owner` (nullable, <=128), `ArchivedUtc` (nullable), plus existing `CampaignId` used by L4 campaigns; indexes added for L4 lookup/filter paths. Existing tables/columns were not destructively altered. Full schema is in the EF model/migration and `docs/API/management-openapi.v1.json` exposes additive DTO fields (`applicationId`, `owner`, `campaignId`). Rollback guidance: keep additive schema; disable flags.

## RC Addendum (2026-12-28) - RC Migration

Additive migration `20261228112531_RC_DistributedCoordination`:
- Adds `ClaimedBy` (nvarchar 128 null), `ClaimToken` (uniqueidentifier null, EF concurrency token), `ClaimedUntilUtc` (datetime2 null) to `integrations.Outbox`, `links.WebhookDeliveries`, `links.Notifications`, `links.ScheduledReports`, `links.Jobs`.
- Adds `links.WorkerLeases` (`Id` PK, `WorkerName`, `ResourceKey`, `OwnerId`, `LeaseToken`, `AcquiredUtc`, `RenewedUtc`, `ExpiresUtc`; unique `(WorkerName,ResourceKey)`, index `ExpiresUtc`).
- Adds `IX_Outbox_SentUtc_NextAttemptUtc`; converts `IX_WebhookDeliveries_SubscriptionId_EventId` to unique filtered on `[ReplayOfDeliveryId] IS NULL` (pre-upgrade duplicate check required). No destructive column/table drops or data deletion.
- EF pending model check: none. Chain fresh LocalDB validated; real SQL Server 2022 upgrade/backup/restore/DR remains Pending. Details `FINAL_DATABASE_REVIEW.md`.
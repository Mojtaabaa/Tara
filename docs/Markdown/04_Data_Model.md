# مدل داده و ERD

> TARA | نسخه 0.1 | پیشنهادی برای تصویب | 2026-12-21

## اصول
SQL Server 2022، پایگاه TARA_DB با schemaهای config، identity، ops و audit. اطلاعات runtime و counters per request در حافظه و telemetry store؛ نه SQL. تمام زمان‌ها UTC و شناسه‌ها ثابت؛ UI می‌تواند تاریخ محلی نمایش دهد. مدل منطقی زیر برای migration اولیه قابل تکمیل است؛ نام ستون‌ها قرارداد پیشنهادی است.
## فرهنگ داده
| جدول | ستون‌های کلیدی و نوع | قواعد و ایندکس | فاز |
| --- | --- | --- | --- |
| Environments | Id uniqueidentifier PK; Name nvarchar(64) UQ; IsProduction bit | ریشه scope؛ عدم حذف محیط فعال | 1 |
| Applications | Id uniqueidentifier PK; EnvironmentId FK; Name nvarchar(64); RowVersion rowversion | UQ(EnvironmentId,Name) | 1 |
| Tenants | Id uniqueidentifier PK; ExternalKey nvarchar(128) UQ; Enabled bit | سیاست tenant؛ عدم اعتماد به header دلخواه | 3 |
| Clusters | Id uniqueidentifier PK; EnvironmentId FK; ApplicationId FK; Key nvarchar(64); Policy nvarchar(32); HealthPolicyId FK; RowVersion rowversion | UQ(EnvironmentId,Key)؛ policy مجاز | 1 |
| Routes | Id uniqueidentifier PK; EnvironmentId FK; ClusterId FK; Key nvarchar(64); HostsJson nvarchar(max); Path nvarchar(512); Order int; TransformsJson nvarchar(max); Enabled bit; RowVersion rowversion | UQ(EnvironmentId,Key)؛ FK هم‌محیطی؛ JSON valid | 1 |
| Destinations | Id uniqueidentifier PK; ClusterId FK; Key nvarchar(64); Address nvarchar(2048); Weight int; Enabled bit; RowVersion rowversion | UQ(ClusterId,Key)؛ weight 1..100؛ URI validation | 1 |
| HealthPolicies | Id uniqueidentifier PK; EnvironmentId FK; IntervalSec int; TimeoutSec int; FailureCount int; RecoveryCount int; Path nvarchar(512); GraceSec int | CHECK timeout<interval و اعداد مثبت | 1 |
| ConfigurationVersions | Id bigint PK identity; EnvironmentId FK; Number bigint; SchemaVersion int; Hash char(64); Snapshot nvarchar(max); CreatedUtc datetime2; ActorId FK nullable; SourceVersionId FK nullable | UQ(EnvironmentId,Number)؛ immutable، SHA256؛ CAS محیط | 1 |
| EnvironmentState | EnvironmentId PK/FK; PublishedVersionId FK nullable; DraftRevision rowversion | یک pointer؛ publish transaction | 1 |
| ProxyNodes | Id uniqueidentifier PK; EnvironmentId FK; Name nvarchar(64); IdentityThumbprint nvarchar(128); LastSeenUtc datetime2; Enabled bit | UQ(EnvironmentId,Name)؛ index LastSeenUtc | 1/2 |
| NodeConfigurationStates | NodeId FK; VersionId FK; State nvarchar(16); AppliedUtc datetime2 nullable; ErrorCode nvarchar(64) nullable | PK(NodeId,VersionId)؛ ACK فقط همان node | 1/2 |
| Certificates | Id uniqueidentifier PK; EnvironmentId FK; Thumbprint nvarchar(128); SecretReference nvarchar(512); ExpiryUtc datetime2 | private key در Windows certificate store؛ نه SQL | 2 |
| Users / Roles / UserRoles | ASP.NET Core Identity schema یا external subject mapping؛ role Admin/Viewer | UQ subject؛ بدون plaintext password | 1 |
| AuditLogs | Id bigint PK identity; Actor nvarchar(128); Action nvarchar(64); TargetId nvarchar(128); VersionId FK nullable; Outcome nvarchar(32); TraceId nvarchar(64); AtUtc datetime2 | append-only؛ index AtUtc, Actor؛ redaction | 1 |
| TrafficPolicies | Id uniqueidentifier PK; EnvironmentId FK; RouteId FK nullable; TenantId FK nullable; PolicyJson nvarchar(max); RowVersion rowversion | scope و JSON schema؛ quota bounds | 3 |
| SecurityPolicies | Id uniqueidentifier PK; EnvironmentId FK; RouteId FK; PolicyJson nvarchar(max) | secret reference؛ tenant mapping | 3 |
| AlertRules / IncidentEvents | Id uniqueidentifier PK; scope FK; Type nvarchar(64); State; OccurredUtc; DedupKey | index زمان و dedup؛ cooldown | 3 |
| Outbox | EventId uniqueidentifier PK; EventType nvarchar(64); Payload nvarchar(max); Attempts int; NextAttemptUtc datetime2; SentUtc nullable | transaction؛ retry و dead letter | 3 |
| DeploymentPolicies | Id uniqueidentifier PK; EnvironmentId FK; RouteId FK; PolicyJson nvarchar(max); RowVersion rowversion | weights مجموع 100؛ rollout state | 4 |
## روابط ERD
![مدل روابط داده](../Contracts/erd.png)
Environment 1:N Applications, Clusters, Routes, HealthPolicies, ConfigurationVersions, ProxyNodes. Application 1:N Clusters. Cluster 1:N Routes, Destinations. HealthPolicy 1:N Clusters. Environment 1:1 EnvironmentState. ConfigurationVersion 1:N NodeConfigurationStates و self-reference برای rollback. ProxyNode 1:N NodeConfigurationStates. User N:M Role. Tenant 1:N TrafficPolicies. Route 1:N deployment/security/traffic policies.
## قواعد کلیدی
Composite FK یا constraint/application transactional validation برای عدم ارجاع cross-environment؛ delete restrict برای اشیای referenced. حذف فیزیکی نسخه منتشرشده ممنوع تا retention مصوب. Published pointer و immutable snapshot در transaction واحد. rowversion صرفاً concurrency token باینری؛ timestamp زمانی نیست. API ETag از توکن opaque. Hash بر bytes canonical UTF-8 snapshot؛ schemaVersion مستقل از Number. ایندکس روی همه FKهای پرتکرار و زمان audit. Backup رمزگذاری‌شده و restore تمرینی. داده حساس در snapshot قرار نگیرد، فقط reference.
## مدل وضعیت
Destination runtime: Unknown → Healthy پس از موفقیت لازم؛ Healthy → Unhealthy بعد از policy failure؛ Disabled و Draining override عملیاتی مستقل. Node apply: Pending → Applied/Failed/Superseded؛ نسخه‌ای که رد شده active نیست. Publish ابتدا Draft → Validated → Published؛ rollback همیشه version جدید. Incident: Open → Acknowledged → Resolved؛ رویداد duplicate update شود نه پیام تکراری.
## رویه Migration
ایجاد environment و Admin bootstrap خارج از migration با secret one-time؛ seed policy پایه. استفاده EF Core migrations با حساب deployment جدا، نه sysadmin runtime. قبل از ارتقا backup و بررسی compatibility؛ schema expand/contract و rollback برنامه بدون rollback تخریبی schema. تست SQL Server واقعی و concurrency. Retention پیش‌فرض پیشنهادی Audit=365 روز، raw log=30 روز، snapshot حداقل 20 نسخه؛ قابل تصویب و تعدیل براساس مشتری.

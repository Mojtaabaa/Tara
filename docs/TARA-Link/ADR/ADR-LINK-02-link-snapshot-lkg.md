# ADR-LINK-02: انتشار تنظیمات Link با Snapshot/LKG اتمیک و هم‌نسخه

## Status
Proposed

## Context
TARA از قبل Snapshot منتشرشده Immutable، LKG محلی، فایل `gateway.json` و مکانیزم Publish/Rollback دارد (`SnapshotPublishService`, `LkgSnapshotWriter`, `GatewayLkgWriter`). Data Plane نباید در مسیر Redirect به SQL یا Control Plane مراجعه کند. تنظیمات Link باید با همان مدل منتشر شود و Rollback هم‌زمان ReverseProxy، Gateway و Link را برگرداند.

## Decision
- یک `LinkSnapshotCompiler` در Control Plane، سند Canonical `links.json` را از SQL تولید می‌کند: `version`, `schemaVersion`, `sha256`, `resolver` شامل دامنه‌ها، لینک‌ها، سیاست Query/Redirect، تنظیمات و (در L3) Routing/Experiment/Health.
- `LinkLkgWriter` فایل `links.json` را اتمیک می‌نویسد (`tmp` + `File.Move(overwrite:true)`) در همان پوشه LKG و در جریان Publish و Rollback موجود فراخوانی می‌شود.
- `links.json` هیچ Secret/Hash رمز/Token ندارد؛ فقط Flag سیاست (`RequiresPassword`, `SingleUse`, `MaxUses`) و Referenceهای لازم.
- Data Plane با `LinkResolverPolicyProvider` فایل را می‌خواند، `schemaVersion` و `sha256` را بررسی می‌کند، ساختار Immutable می‌سازد و با `FileSystemWatcher` نسخه جدید را اتمیک جایگزین می‌کند. فایل نامعتبر هرگز نسخه معتبر حافظه را خراب نمی‌کند.
- Readiness در حالت `ResolverEnabled=true` فقط با Snapshot معتبر Link سالم است؛ در غیر این صورت 503 (Fail Closed).
- Host ثبت‌شده به‌عنوان LinkDomain نباید با Route/Cluster موجود تعارض داشته باشد؛ Publish Validation تعارض را رد می‌کند.

## Consequences
- تغییرات Link بدون Restart و بدون SQL در Hot Path به Nodeها می‌رسد.
- زمان اعمال = چرخه Publish/Watcher (SLO مستند ≤ 5s در حالت محلی)؛ برای لینک مخرب، غیرفعال‌سازی فوری از همین مسیر انجام می‌شود.
- نسخه‌های قدیمی Node که Section Link را نمی‌شناسند باید در Publish لحاظ شوند (سازگاری Rolling Upgrade مستند).
- Rollback موجود (فعال‌سازی نسخه قدیمی) باید هر سه فایل را بازنویسی کند؛ تست Integration لازم است.

## References
`SnapshotPublishService.cs`, `LkgSnapshotLoader.cs`, `GatewayLkgWriter.cs`, `TaraProxyConfigProvider.cs`

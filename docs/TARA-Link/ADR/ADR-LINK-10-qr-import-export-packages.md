# ADR-LINK-10: بسته‌های QR Code و Import/Export (نیازمند تأیید بسته جدید)

## Status
Proposed — **نیازمند تأیید صریح بسته‌های جدید**

## Context
الزامات L2 تولید QR معتبر (PNG/SVG، ECC، رنگ، حاشیه، لوگو، شفاف) و Import/Export CSV/Excel و Decode تست را می‌خواهند. پیاده‌سازی کامل QR Encoder/Decoder یا XLSX Writer از صفر پرخطر و پرهزینه است. AGENTS.md افزودن بسته جدید را نیازمند دلیل معماری و تأیید می‌داند.

## Decision
- پیشنهاد بسته‌ها با دلیل:
  - `QRCoder` (MIT): تولید QR استاندارد PNG/SVG با کنترل ECC/اندازه/رنگ/حاشیه.
  - `ZXing.Net` (Apache-2.0، فقط پروژه تست): Decode واقعی QR برای اثبات اسکن‌پذیری پس از تغییرات.
  - `ClosedXML` (MIT): خواندن/نوشتن XLSX با API امن و بدون Office Interop.
- CSV Import/Export با کد داخلی (بدون بسته) و Sanitize Formula Injection (پیشوند امن/Quote) پیاده‌سازی می‌شود.
- لوگو در SVG به‌صورت Embed (با اعتبارسنجی فایل/اندازه) و در PNG در صورت نیاز با `SkiaSharp` (بسته جداگانه، نیازمند تأیید مجدد) یا در فاز اول فقط SVG/Png بدون لوگو؛ تصمیم نهایی هنگام L2.
- همه بسته‌ها با نسخه Pin، Lock File و Vulnerability Scan CI اضافه می‌شوند؛ لایسنس ثبت می‌شود.
- اگر تأیید رد شود: QR/Excel با پیاده‌سازی محدود داخلی یا قابلیت به فاز بعد منتقل می‌شود و ACهای L2 مربوطه Pending می‌مانند.

## Consequences
- کاهش ریسک تولید QR/Excel نادرست و زمان توسعه.
- افزودن وابستگی جدید نیازمند تصویب و بررسی امنیت Supply Chain (T-25) است.
- `TARA.LinkResolver` و Data Plane به هیچ‌یک از این بسته‌ها وابسته نمی‌شوند؛ فقط Control Plane.

## References
`GAP-16`, `GAP-17`, `SECURITY_THREAT_MODEL.md` T-25/T-26, `AGENTS.md`

## L2 Implementation Update (2026-12-28) — Accepted for L2 Development

- **Status:** Accepted for L2 implementation (D-04).
- Selected packages per `L2_PACKAGE_REVIEW.md`: `QRCoder 1.10.0` (MIT), `ZXing.Net 0.16.11` (Apache-2.0, UnitTests decode verification only), `ClosedXML 0.105.1` (MIT); central versions pinned in `Directory.Packages.props`, lock files updated, vulnerability scan clean across all 20 projects.
- QR generation supports PNG/SVG, size, colors, transparent background, quiet zone, ECC L/M/Q/H, PNG logo overlay (max 256 KB, max 1024px, RGB/RGBA non-interlaced, strict parser), reusable templates and bulk ZIP (max 100 links). QR payload contains only the short URL, never destination URL. SVG logo uploads and malformed/oversized logos are rejected. Tests decode generated PNG/color/logo variants with ZXing.Net.
- CSV/Excel import/export is bounded (2 MB file, 2000 rows, max 100 bulk IDs per request), background jobs with progress/cancel/restart/error-report/download, duplicate policies Skip/Update/Fail, formulas rejected on import, formula injection neutralized (`'` prefix / text cells) on export, password/secret columns rejected and never exported. Tenant/environment isolation and job visibility scope enforced.

## References (L2 additions)
`LinkQrService.cs`, `LinkQrImageRenderer.cs`, `LinkImportExportService.cs`, `LinkQrController`, `LinkBulkController`, `LinkL2QrAndBulkTests.cs`, `L2_PACKAGE_REVIEW.md`
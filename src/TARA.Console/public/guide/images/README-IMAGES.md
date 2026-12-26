# راهنمای تصاویر سایت TARA (`guide/images`)

نسخهٔ هم‌تراز راهنما: **v0.3.8**

## ۱) چگونه تصویر را تحویل دهید (برای عامل / توسعه‌دهنده)

| قانون | توضیح |
|--------|--------|
| **پوشه** | `src/TARA.Console/public/guide/images/` (روی سرور: `TARA.Console/guide/images/`) |
| **نام فایل** | حتماً `{ASSET_ID}.png` — مثلاً `entity-map.png` |
| **فرمت** | PNG یا WebP؛ عرض پیشنهادی **۱۲۰۰–۱۶۰۰px**؛ پس‌زمینه روشن یا شفاف |
| **فهرست** | `manifest.json` — هر `id` همان نام فایل بدون پسوند |
| **در چت با عامل** | یک خط اول: `ASSET_ID: entity-map` سپس فایل یا مسیر کامل |

### قالب پیام پیشنهادی (کپی کنید)

```text
TARA guide images delivery
ASSET_ID: entity-map
FILE: entity-map.png
Notes: (اختیاری — نسخهٔ ویرایش‌شده / منبع AI)
```

برای چند فایل: ZIP بسازید و `manifest-delivery.txt` داخل ZIP:

```text
entity-map.png
traffic-flow.png
publish-pipeline.png
```

## ۲) دارایی‌ها و پرامپت تولید تصویر (English — for image AI)

Use style for all: **clean flat technical diagram**, teal accent `#0D9488`, white/light gray background, dark gray text, **no logos**, **no watermark**, labels in **English** (we add Persian captions in HTML). 16:9 or 4:3 landscape.

### `entity-map` (required)

**Prompt:**

```text
Technical architecture diagram for an enterprise reverse-proxy control plane product named TARA. Show a large rounded box "Environment (e.g. Production)" containing: multiple "Cluster" boxes (each with 2-3 "Destination" server icons inside), several "Route" cards with arrows labeled Host/Path pointing to Cluster IDs. Outside the environment box on the right: two "Proxy Node" servers labeled edge-1 and edge-2 with dashed arrows "Published snapshot" from a "Configuration Version / Publish" cylinder in the control plane. At the top: "Web Console" connected to "Management API + SQL". Use arrows with short labels: contains, references, applies to. Flat vector infographic, teal #0D9488 accents, professional documentation style, high contrast, readable at 1200px width.
```

### `traffic-flow` (required)

**Prompt:**

```text
Left-to-right flow diagram: "End user browser" -> "HTTPS" -> "TARA Proxy Node" -> "YARP Route match (Host + Path)" -> "Cluster (load balance)" -> three backend servers "LMS / API / Portal". Show one example URL path "/lms/courses" matching route to cluster "lms". Minimal icons, teal accent #0D9488, white background, no 3D, documentation illustration.
```

### `publish-pipeline` (required)

**Prompt:**

```text
Horizontal pipeline infographic for operators: steps 1 Save draft (Clusters/Routes in console) -> 2 Validate (checkmark shield) -> 3 Plan (preview version number + hash) -> 4 Optional Approval badge for Production -> 5 Publish snapshot -> arrows to multiple Proxy Nodes syncing. Label "Draft in SQL" vs "Live traffic on nodes". Teal #0D9488, flat design, clear numbered steps 1-5.
```

### `install-topology` (recommended — technical guide)

**Prompt:**

```text
On-prem Windows server deployment diagram: Internet/users -> IIS HTTPS site "Console SPA" with rewrite /api to "Management API :5116" on localhost; separate "TARA.Proxy" service :5080; SQL Server database; optional second server with second Proxy node. Show Windows services icons. Teal accents, light background, enterprise doc style.
```

### `control-data-planes` (recommended — architecture)

**Prompt:**

```text
Two-plane diagram: upper "Control Plane" box Console + Management API + SQL (configuration, publish, audit); lower "Data Plane" multiple Proxy nodes handling user HTTP traffic. Solid arrow down "snapshot sync", dashed arrow up "heartbeat + health". Teal #0D9488, minimal flat vector.
```

### `canary-traffic` (optional)

**Prompt:**

```text
Traffic split diagram: single Route "route-api" fork 90% to stable cluster v1 and 10% to canary cluster v2, pie or fork arrows labeled percentages. Teal accent, simple infographic.
```

### `multi-node-sync` (optional)

**Prompt:**

```text
Two identical proxy servers edge-1 and edge-2 both showing "Applied version 42" receiving same snapshot from central Publish event. Equal sign between nodes. Teal accent, documentation style.
```

### `console-environment-bar` (optional)

**Prompt:**

```text
Stylized UI wireframe mockup (not screenshot): top bar with environment dropdown "Production", edit/delete buttons, left sidebar menu items Clusters Routes Configuration Nodes. Monochrome wireframe with teal highlights only on environment selector. Flat, no real brand logos.
```

## ۳) پس از تحویل تصاویر

1. فایل‌ها را در این پوشه قرار دهید.
2. در صورت تعویض `webp`، `manifest.json` → فیلد `file` را به‌روز کنید.
3. `npm run build` کنسول یا به‌روزرسانی `TARA.Console` روی سرور.
4. در چت: `ASSET_ID: …` + درخواست «جایگزینی در راهنما» اگر جای HTML نیاز به تغییر دارد.
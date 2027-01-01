# TARA Design Tokens

منبع حقیقت کد:

- رنگ‌ها و Theme: `src/TARA.Console/src/design-system/tokens/colors.ts` و `src/TARA.Console/src/design-system/theme.ts`
- Metrices: `src/TARA.Console/src/design-system/tokens/metrics.ts`
- تایپوگرافی: `src/TARA.Console/src/design-system/tokens/typography.ts`
- Aliasهای CSS: `src/TARA.Console/src/assets/styles/tokens.scss`

هیچ صفحه‌ای نباید رنگ یا مقدار ظاهری جدید را به‌صورت پراکنده تعریف کند؛ در صورت نیاز توکن جدید ابتدا در `design-system/tokens` اضافه و سپس در این سند ثبت می‌شود.

## ۱. Semantic Colors

| Token | Light | Dark | کاربرد |
|---|---|---|---|
| `primary` | `#0F766E` | `#2DD4BF` | عملیات اصلی، تأکید، Focus |
| `primary-darken-1` | `#115E59` | `#14B8A6` | Hover/Pressed |
| `on-primary` | `#FFFFFF` | `#042F2E` | متن روی Primary |
| `secondary` | `#526071` | `#94A3B8` | عملیات ثانویه، متن کم‌تأکید |
| `success` | `#15803D` | `#4ADE80` | موفقیت، Enabled، Healthy |
| `info` | `#0369A1` | `#38BDF8` | اطلاع‌رسانی |
| `warning` | `#B45309` | `#FBBF24` | هشدار، Pending، Draining |
| `error` | `#DC2626` | `#F87171` | خطا، حذف، Unhealthy |
| `background` | `#F1F5F9` | `#0B1B2B` | پس‌زمینهٔ صفحه |
| `surface` | `#FFFFFF` | `#12283D` | کارت، Dialog، جدول |
| `on-surface` | `#1F2937` | `#E2E8F0` | متن روی سطح |
| `chart-grid` | `#E2E8F0` | `#2D4960` | خطوط راهنمای نمودار |
| `chart-label` | `#475569` | `#B9CBD9` | برچسب نمودار |
| `overlay-scrim-background` | `#0F172A` | `#020617` | Backdrop |

CSS Aliasها شامل `--tara-color-primary`، `--tara-color-success`، `--tara-color-error`، `--tara-color-warning`، `--tara-color-info`، `--tara-color-surface`، `--tara-color-border` و `--tara-color-disabled` هستند و به `var(--v-theme-*)` متصل می‌شوند تا Light/Dark همگام بمانند.

## ۲. Typography

- Font اصلی: `Vazirmatn, Tahoma, "Segoe UI", sans-serif`
- Monospace برای URL/شناسه/کد: `Consolas, "Cascadia Mono", monospace`
- Scale موجود حفظ شده: `h1` تا `h6`، `subtitle-1/2`، `body-1/2`، `caption` (تعریف در `@core/scss/template/libs/vuetify/_variables.scss`).
- عنوان صفحه: `text-h5`/`VCardTitle` استاندارد؛ عنوان بخش: `text-subtitle-1`؛ توضیح: `text-body-2 text-medium-emphasis`؛ راهنما: `text-caption`.

## ۳. Spacing

پایه ۴ پیکسل: `0`, `0.25rem (4px)`, `0.5rem (8px)`, `0.75rem (12px)`, `1rem (16px)`, `1.25rem (20px)`, `1.5rem (24px)`, `2rem (32px)`, `2.5rem (40px)`.
نام‌گذاری CSS: `--tara-space-xs` تا `--tara-space-4xl`.

## ۴. Sizing

| مورد | Small | Default | Large |
|---|---:|---:|---:|
| ارتفاع کنترل/دکمه | ۳۲px | ۴۰px | ۴۸px |
| ارتفاع فیلد | compact: ۴۰px | comfortable: ۴۸px | — |
| هدف لمسی موبایل | حداقل ۴۴px | — | — |
| آیکون | ۱۶/۱۸/۲۰px | ۲۴px | ۳۲/۴۸px (Empty) |

## ۵. Radius و Border

`xs=2px`, `sm=4px`, `md=6px`, `lg=8px`, `xl=10px`, `pill=999px`.
Border استاندارد: `1px solid rgba(var(--v-border-color), var(--v-border-opacity))`؛ Focus Ring: `2px` با Offset `2px`.

## ۶. Elevation / Shadows

| Token | کاربرد |
|---|---|
| `flat` | بدون سایه |
| `card` | کارت‌های معمولی |
| `menu` | Dropdown/Menu/Popover |
| `dialog` | Modal/Dialog |
| `notification` | Toast/Host اعلان |

## ۷. Motion

`fast=150ms`، `normal=200ms`، `slow=300ms`، Easing استاندارد `cubic-bezier(0.4, 0, 0.2, 1)` و احترام کامل به `prefers-reduced-motion`.

## ۸. Z-Index

| Token | مقدار |
|---|---:|
| `sticky` | 10 |
| `navbar` | 100 |
| `navOverlay` | 1002 |
| `nav` | 1003 |
| `dialog` | 2400 |
| `skipLink` | 3000 |
| `notification` | 3100 |

## ۹. Breakpoints

الگوی Vuetify: `xs < 600`, `sm 600–959`, `md 960–1279`, `lg 1280–1919`, `xl ≥ 1920`. Overlay Nav زیر `lg` فعال می‌شود.

## ۱۰. قواعد استفاده

- در Templateها از کلاس‌های Semantic ووتیفای و CSS Variables استفاده شود.
- در Chartها از `lightColors`/`darkColors` یا `chartTheme` مشترک استفاده شود.
- رنگ‌های Hardcoded جدید مجاز نیستند؛ تنها استثناهای مستند مثل QR Black/White و Backdrop برش تصویر در `tokens.scss` ثبت شده‌اند.
- Inline Styleهای ابعادی جدید ممنوع‌اند؛ در صورت نیاز از کلاس/Utility یا Token استفاده شود.

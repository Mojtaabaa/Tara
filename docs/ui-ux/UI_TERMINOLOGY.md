# TARA UI Terminology Glossary

این واژه‌نامه مبنای کلیدهای `actions.*`، `status.*`، `common.*` و متن‌های جدید است. تفاوت‌های معنایی واقعی حفظ می‌شوند.

## ۱. افعال و عملیات

| Concept | فارسی استاندارد | English | نکته |
|---|---|---|---|
| Create | ایجاد | Create | برای ساخت موجودیت جدید |
| Add | افزودن | Add | برای افزودن مورد به لیست/فرم (مثل مقصد) |
| Save | ذخیره | Save | ذخیرهٔ فرم/تنظیمات |
| Submit | ثبت / ارسال | Submit | Submit فرم/درخواست |
| Confirm | تأیید | Confirm | تأیید عملیات |
| Edit | ویرایش | Edit | جایگزین «اصلاح» در دکمه/عنوان |
| View / Details | مشاهده / جزئیات | View / Details | — |
| Delete | حذف | Delete | حذف منطقی/عادی |
| Purge | حذف دائمی | Delete permanently | تفاوت واقعی با Delete؛ نیاز به تأیید صریح |
| Restore | بازیابی | Restore | بازگردانی از حذف/آرشیو |
| Archive | بایگانی | Archive | — |
| Cancel | انصراف | Cancel | بستن فرم/دیالوگ بدون انجام |
| Close | بستن | Close | بستن پنجره/اعلان |
| Back | بازگشت | Back | ناوبری به صفحه قبل/لیست |
| Reject | رد درخواست | Reject | — |
| Enable / Disable | فعال‌سازی / غیرفعال‌سازی | Enable / Disable | — |
| Refresh | بازخوانی | Refresh | برای بارگذاری مجدد داده‌ها یکسان‌سازی شد |
| Reload | بارگذاری مجدد | Reload | فقط برای Reload فنی/کش در صورت نیاز مستند |
| Search | جست‌وجو | Search | جایگزین «جستجو» با نیم‌فاصله/همزهٔ استاندارد |
| Clear filters | پاک‌کردن فیلترها | Clear filters | — |
| Download / Export | دانلود / خروجی | Download / Export | — |
| Upload / Import | بارگذاری / ورود | Upload / Import | — |
| Print | چاپ | Print | — |
| Copy | کپی | Copy | — |
| Retry | تلاش مجدد | Retry | — |
| Duplicate | ایجاد نسخه مشابه | Duplicate | — |
| Preview | پیش‌نمایش | Preview | — |

## ۲. وضعیت‌ها

| Semantic | فارسی | English | Tone |
|---|---|---|---|
| Active / Enabled / Healthy / Online / Published / Applied / Completed / Approved / Verified | فعال / سالم / آنلاین / منتشرشده / تکمیل‌شده / تأییدشده | Active / Enabled / Healthy / Online / Published / Applied / Completed / Approved / Verified | success |
| Pending / In Progress / Draining / Degraded / Warning | در انتظار / در حال انجام / در حال تخلیه / افت‌کرده / هشدار | Pending / In progress / Draining / Degraded / Warning | warning |
| Draft / Upcoming / Unknown | پیش‌نویس / پیش‌رو / نامشخص | Draft / Upcoming / Unknown | info |
| Failed / Error / Unhealthy / Offline / Rejected / Expired | ناموفق / خطا / ناسالم / آفلاین / ردشده / منقضی | Failed / Error / Unhealthy / Offline / Rejected / Expired | error |
| Disabled / Inactive / Cancelled / Archived | غیرفعال / غیرفعال / لغوشده / بایگانی‌شده | Disabled / Inactive / Cancelled / Archived | neutral |

وضعیت‌های اختصاصی ماژول‌ها (مثل `CircuitOpen` یا `Draining` در نودها) با `TaraStatusBadge` و `label` همان ماژول نمایش داده می‌شوند؛ نگاشت Tone در `design-system/status.ts` انجام می‌شود.

## ۳. واژگان دامنه

- **کلاستر (Cluster)**، **مقصد (Destination)**، **مسیر (Route)**، **نود پراکسی (Proxy Node)**، **محیط (Environment)**، **نسخهٔ پیکربندی (Configuration Version)**، **انتشار (Publish)**، **تأیید انتشار (Approval)**، **نگهداری (Maintenance)**، **سلامت (Health)**، **رهگیری (Trace)**.
- اصطلاحات فنی نام‌گذاری‌شده مثل `Host`, `Path`, `Order`, `PathRemovePrefix`, `RoundRobin`, `Session Affinity`, `Snapshot`, `LKG`, `mTLS` ترجمه نمی‌شوند و در صورت نیاز توضیح فارسی کنار آن‌ها می‌آید.

## ۴. استثناها

- نام فیلدهای فنی UTM (`utm_source`, `utm_medium`, `utm_campaign`, `utm_term`, `utm_content`) و فیلدهای Query/Header باید انگلیسی و LTR بمانند.
- نام پروتکل‌ها/فناوری‌ها (HTTP/HTTPS، DNS، TLS، OIDC، JWT، SQL، IIS، ARR) ترجمه نمی‌شوند.
- پیام‌های خطای Backend در صورت نبود ترجمهٔ اختصاصی از `parseApiError` می‌آیند؛ در صورت امکان به پیام کاربرپسند در Locale نگاشت شوند.

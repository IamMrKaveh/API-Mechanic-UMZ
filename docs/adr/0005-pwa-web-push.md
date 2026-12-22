# ADR-0005: PWA و Web Push

- وضعیت: پذیرفته‌شده
- تاریخ: 2026-12-22

## تصمیم

- Frontend از `@angular/service-worker` هم‌نسخه با `@angular/core` (22.3.2) استفاده می‌کند.
  `ngsw-config.json` فقط app shell و assetهای استاتیک را prefetch می‌کند، تصاویر محصول را با
  `maxSize` کش می‌کند و هیچ dataGroup برای APIهای احراز هویت‌شده، سبد، سفارش یا ادمین ندارد.
- Manifest در `public/manifest.webmanifest` با نام/نام کوتاه Ledka، زبان fa، جهت rtl، start_url `/`،
  display standalone، رنگ‌های `#2563eb`/`#ffffff` و آیکون‌های ۱۹۲/۵۱۲ maskable است.
- درخواست مجوز Web Push فقط با کلیک صریح کاربر («فعال‌سازی اعلان») انجام می‌شود. در iOS راهنمای
  نصب PWA روی صفحه اصلی نمایش داده می‌شود چون Web Push فقط در حالت نصب‌شده پشتیبانی می‌شود.
- Cloudflare `_headers` برای `/ngsw-worker.js` و `/ngsw.json` هدر `Cache-Control: no-cache` می‌گذارد.
- Backend: `PushSubscription` با Endpoint یکتا، `PushController` (کلید عمومی VAPID، subscribe،
  unsubscribe)، `IWebPushSender` با کتابخانه WebPush و `VapidOptions` (Subject/PublicKey/PrivateKey).
  پاسخ 404/410 endpoint را منقضی می‌داند و اشتراک را حذف می‌کند.
- کانال WebPush در `NotificationService` رعایت `NotificationPreference.WebPushConsent` و نوع اعلان را
  می‌کند؛ بنابراین مسیر سبد رها‌شده هم در صورت فعال بودن flag و اشتراک، Push دریافت می‌کند.
- کلیدهای VAPID فقط از secret/متغیر محیطی (`Vapid__PublicKey`، `Vapid__PrivateKey`) خوانده می‌شوند و
  مقدار واقعی در مخزن نیست. نمونه در `.env.example` ثبت شده است.

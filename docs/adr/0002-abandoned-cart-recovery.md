# ADR-0002: بازیابی سبد رها‌شده

- وضعیت: پذیرفته‌شده
- تاریخ: 2026-12-21

## زمینه

کاربر ثبت‌نام‌شده‌ای که سبدش کالا دارد و ۶۰ دقیقه پس از آخرین فعالیت سفارش نداده باید در سه مرحله
بازیابی شود. کد فعلی `Cart.UpdatedAt` دارد (در `AddItem/RemoveItem/UpdateItemQuantity/Clear/AssignToUser`
به‌روزرسانی می‌شود) و هیچ Job یا ساختار Recovery از قبل وجود ندارد. شماره تلفن کاربر از مسیر OTP
ثبت‌نام شده و تأییدشده محسوب می‌شود؛ فیلد جداگانه `IsPhoneVerified` در مدل وجود ندارد.

## تصمیم

- Job از الگوی موجود `BackgroundService` با `IDistributedLock` و بازه ۵ دقیقه‌ای استفاده می‌کند
  (`AbandonedCartRecoveryJob`) و در ابتدای هر اجرا و نیز داخل Handler، flag
  `AbandonedCartRecovery` را بررسی می‌کند.
- Aggregate جدید `CartRecoveryJourney` با وضعیت‌های `Active/Completed/Cancelled` و timestamp هر
  مرحله (`NotifiedAt`، `SmsSentAt`، `SmsSkippedAt`، `DiscountIssuedAt`) ساخته شد. ایندکس یکتای
  فیلترشده روی `CartId` برای سفرهای `Active` جلوی سفر موازی را می‌گیرد.
- تصمیم هر مرحله در `CartRecoveryDecisionService.DecideNextAction(journey, cart, now, options)`
  خالص و بدون وابستگی زیرساختی است:
  T+۶۰ دقیقه اعلان درون‌برنامه + ایمیل؛ T+۲۴ ساعت پیامک در صورت وجود شماره و رضایت SMS؛
  T+۴۸ ساعت کد تخفیف درصدی یک‌بارمصرف محدود به همان کاربر با اعتبار ۴۸ ساعت.
- سقف: حداکثر یک سفر در ۷ روز برای هر کاربر (`HasJourneySinceAsync`). ثبت سفارش جدید پس از آخرین
  فعالیت سبد، سبد خالی، سبد تسویه‌شده یا غیرفعال‌شدن کاربر سفر را متوقف/لغو می‌کند.
- قبل از هر ارسال timestamp مرحله ذخیره می‌شود و کلید idempotency از `SHA256("{JourneyId}:{stage}")`
  ساخته و در `IIdempotencyService` ثبت می‌شود؛ اجرای دوباره Job پیام تکراری نمی‌فرستد.
- رضایت کانال‌ها به `NotificationPreference` اضافه شد: `SmsConsent` (پیش‌فرض خاموش)،
  `EmailConsent` و `WebPushConsent` (پیش‌فرض روشن). تنظیمات از طریق
  `PUT /api/v1/notification-preferences` قابل تغییر است.
- همه اعداد در `AbandonedCartRecoveryOptions` (`AbandonedCartRecovery` در appsettings) هستند؛
  `BatchSize` به ۱۰۰ محدود شد چون `PaginationBehavior` سقف صفحه را ۱۰۰ می‌گذارد.

## پیامدها

- Migration `AddCartRecoveryJourney` جدول `CartRecoveryJourneys`، ستون‌های رضایت کانال و ایندکس
  یکتای سفر فعال را اضافه می‌کند.
- ارسال ایمیل از `IEmailService` (SMTP در محیط واقعی، فایل در Testing) و پیامک عمومی از
  `ISmsService.SendSmsAsync` (کاوه‌نگار) استفاده می‌کند؛ شماره تلفن و کد تخفیف در لاگ ثبت نمی‌شوند.
- کد تخفیف از `DiscountCode` موجود با محدودیت‌های `SpecificUser` و `MaximumUsagePerUser` ساخته می‌شود.

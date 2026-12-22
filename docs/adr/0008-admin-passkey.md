# ADR-0008: ورود ادمین با Passkey

- وضعیت: پذیرفته‌شده
- تاریخ: 2026-12-22

## زمینه

ورود ادمین در حال حاضر با OTP پیامکی (و گوگل) انجام می‌شود و هیچ پیاده‌سازی WebAuthn در مخزن وجود
نداشت. هدف فاز ۱ افزودن ورود ادمین با Passkey به‌عنوان گزینه‌ای امن‌تر است، بدون اینکه امکان قفل شدن
حساب ادمین در زمان فعال‌سازی حالت اجباری ایجاد شود.

## تصمیم

- **کتابخانه**: از `Fido2` (Fido2NetLib) نسخه ۴.۳.۳ در Infrastructure استفاده می‌شود؛ لایه Application
  فقط قرارداد `IPasskeyService` و DTOهای خودش را می‌شناسد و Fido2NetLib به کد دامنه/اپلیکیشن نشت
  نمی‌کند.
- **دامنه**: aggregate `AdminPasskeyCredential` با `CredentialId` یکتا، `PublicKey`، `SignCount`،
  `AaGuid`، `Name`، `CreatedAt` و `LastUsedAt`. کاهش `SignCount` در دامنه رد می‌شود و در Handler
  ورود، رویداد امنیتی `PasskeySignCountDecreased` در Audit ثبت و ورود رد می‌شود.
- **چالش یک‌بارمصرف**: چالش و گزینه‌های Fido2 با کلید `passkey:register:{flowId}` یا
  `passkey:login:{flowId}` و TTL پنج دقیقه (`PasskeyOptions.ChallengeTtlMinutes`) در کش ذخیره می‌شوند.
  متد `ICacheService.GetAndRemoveAsync` اضافه شد: در Redis با `GETDEL` (`StringGetDeleteAsync`) و در
  حالت InMemory با قفل روی `IMemoryCache`، پس هر چالش فقط یک بار قابل مصرف است.
- **ثبت فقط برای ادمین تازه‌احرازشده**: ثبت Passkey فقط توسط کاربر ادمین مجاز است و فقط اگر در
  `PasskeyOptions.ReauthWindowMinutes` (پیش‌فرض ۵ دقیقه) گذشته احراز هویت کرده باشد. زمان احراز هویت از
  claim `auth_time` توکن دسترسی خوانده می‌شود (`ICurrentUserService.AuthenticatedAt`) که
  `JwtTokenGenerator` هنگام صدور توکن اضافه می‌کند.
- **ورود بدون نام کاربری**: `BeginPasskeyLogin` گزینه‌های assertion را با `allowCredentials` خالی
  (discoverable credential) برمی‌گرداند؛ `CompletePasskeyLogin` اعتبارنامه را با `id` پیدا می‌کند،
  مالکیت `userHandle` را بررسی می‌کند و توکن را از همان مسیر موجود (`ISessionService` +
  `IJwtTokenGenerator`) صادر و refresh token را در کوکی HttpOnly می‌نویسد.
- **RP ID و Origin**: از بخش `Passkey` در appsettings هر محیط خوانده می‌شوند (`localhost` در توسعه و
  `ledka-co.ir` در Production). Originهای مجاز در `PasskeyOptions.AllowedOrigins` فهرست می‌شوند و
  Fido2 آن‌ها را در اعتبارسنجی clientDataJSON اعمال می‌کند.
- **Rate limit**: شروع و تکمیل ورود با `IRateLimitService` بر پایه IP و تنظیمات
  `LoginRateLimitAttempts`/`LoginRateLimitWindowMinutes` محدود می‌شوند.
- **Flagها**: `AdminPasskey` همه مسیرهای ثبت/ورود/فهرست/حذف را کنترل می‌کند. `AdminPasskeyRequired`
  سیاست سخت‌گیرانه ورود است: وقتی روشن باشد، ادمینی که حداقل یک Passkey دارد نمی‌تواند با OTP یا گوگل
  وارد شود و باید از Passkey استفاده کند؛ ادمینی که هنوز هیچ Passkey ندارد می‌تواند با OTP وارد شود
  تا اولین Passkey خود را ثبت کند (جلوگیری از قفل شدن حساب). حذف آخرین Passkey وقتی
  `AdminPasskeyRequired` روشن است ممنوع است. روشن‌کردن این flag در Production فقط پس از اطمینان از
  ثبت Passkey برای همه ادمین‌ها توصیه می‌شود.
- **Frontend**: بدون افزودن وابستگی جدید از `navigator.credentials` بومی استفاده می‌شود. دکمه «ورود
  ادمین با کلید دسترسی» در صفحه ورود فقط با روشن بودن `adminPasskey` نمایش داده می‌شود و گزینه OTP
  همیشه باقی می‌ماند. صفحه `/admin/security` فهرست، ثبت و حذف Passkey را مدیریت می‌کند.
- **Migration**: `AddAdminPasskeys` جدول `AdminPasskeyCredentials` با ایندکس یکتای `CredentialId` و
  ایندکس `UserId` و FK به `Users` (Cascade).

## پیامدها

- در محیط‌های بدون HTTPS (به‌جز localhost) مرورگر WebAuthn را غیرفعال می‌داند؛ مستندات راه‌اندازی باید
  HTTPS را الزامی کند.
- چالش‌ها در حالت توسعه/تست در حافظه فرآیند و در Production در Redis نگه داشته می‌شوند؛ در استقرار
  چندنمونه‌ای `Cache:UseRedis=true` الزامی است.

## گزینه‌های ردشده

- **ذخیره چالش در دیتابیس**: نیازمند جدول و پاک‌سازی دوره‌ای بود؛ کش با TTL و `GETDEL` ساده‌تر و
  کافی است.
- **افزودن `@simplewebauthn/browser` در فرانت‌اند**: API بومی مرورگر برای create/get کافی است و
  تبدیل base64url در mapper خالص انجام می‌شود.
- **اجبار کامل OTP را در حالت `AdminPasskeyRequired` بدون استثنا**: خطر قفل شدن ادمین‌های بدون
  Passkey را داشت.

# ADR-0001: سیاست Feature Flag فاز ۱

- وضعیت: پذیرفته‌شده
- تاریخ: 2026-12-21

## زمینه

قابلیت‌های فاز ۱ (بازیابی سبد رها‌شده، ارجاع، کارت هدیه، Web Push، پرسش و پاسخ محصول و
Passkey ادمین) باید بدون تغییر رفتار قبلی سیستم قابل خاموش شدن باشند. زیرساخت Feature
Management در `SharedContracts/FeatureManagement/FeatureFlags.cs` و سکشن `FeatureManagement`
در `Presentation/appsettings.json` از قبل وجود دارد و `ValidateFeatureFlagsPresence` حضور همه
کلیدها را در استارت بررسی می‌کند.

## تصمیم

- کلیدهای جدید به `FeatureFlags.All` اضافه شدند:
  `AbandonedCartRecovery`، `ReferralProgram`، `GiftCards`، `WebPush`، `ProductQnA`،
  `AdminPasskey` و `AdminPasskeyRequired`.
- مقدار پایه در `appsettings.json` (محیط توسعه و تست) برای همه قابلیت‌های فاز ۱ `true` است.
  `appsettings.Production.json` همه آن‌ها را صریحاً `false` می‌کند.
- `AdminPasskeyRequired` یک flag سخت‌گیرانه است: وقتی روشن باشد ورود ادمین با رمز/OTP فقط برای
  ثبت Passkey مجاز است. پیش‌فرض آن در همه محیط‌ها `false` است و روشن‌کردن آن در Production
  تصمیم عملیاتی است.
- هر Handler/Job در ابتدای کار flag مربوطه را از `IFeatureManager` می‌خواند. خاموش بودن flag
  یعنی هیچ نوشتن، ارسال یا تغییر رفتاری انجام نشود.
- تست‌های معماری (`FeatureFlagsTests`، `ConfigurationValidationExtensionTests`) فهرست flagها را
  از `FeatureFlags.All` می‌خوانند و Presence همه را بررسی می‌کنند.

## پیامدها

- Production تا زمانی که تیم عملیات flag را روشن نکند رفتار قبلی را دارد.
- افزودن هر flag جدید نیازمند به‌روزرسانی هم‌زمان `appsettings.json`،
  `appsettings.Production.json` و `.env.example` است.

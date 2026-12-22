# مستندات Mechanic API

این پوشه مرجع رسمی مستندات پروژه است. همه اسناد به زبان فارسی و بر پایه کد واقعی مخزن نوشته شده‌اند؛
نام کلاس‌ها، مسیرها و اصطلاحات فنی به همان شکل انگلیسی کد باقی مانده‌اند.
سند حاضر فهرست اصلی، درخت کامل اسناد و نقشه راه فازهای بعدی داکیومنت‌سازی است.

## درباره پروژه

Mechanic API یک API فروشگاهی اینترنتی روی .NET 11 است که با معماری Clean و الگوی CQRS سازمان‌دهی شده است.
دامنه در ۲۱ ماژول مستقل (کاتالوگ، سفارش، پرداخت، کیف پول، انبار، تخفیف، نظر و ...) تقسیم شده و هر ماژول به‌صورت عمودی در
لایه‌های `Domain`، `Application`، `Infrastructure` و `Presentation` امتداد یافته است. ذخیره‌سازی روی PostgreSQL با EF Core،
کش و قفل توزیع‌شده روی Redis، جست‌وجو روی Elasticsearch و پیام‌رسانی داخلی بر پایه Outbox و MediatR است.

| مشخصه | مقدار |
|---|---|
| Solution | `API.sln` با ۷ پروژه |
| نسخه SDK | `11.0.100` (طبق `global.json`) |
| دیتابیس | PostgreSQL / Npgsql (`Infrastructure/Persistence/Context/DBContext.cs`) |
| الگوی درخواست | CQRS با MediatR ۱۴ و FluentValidation |
| نقطه ورود اجرا | `Presentation/Program.cs` |
| نام‌های به‌کاررفته در کد | عنوان Swagger: «Ledka API» — نام برنامه در لاگ Serilog: «Mechanic.Api» |

گزارش آخرین Migration زیرساخت: [DOTNET11-MIGRATION-REPORT.md](../DOTNET11-MIGRATION-REPORT.md).

## نقشه اسناد موجود

| سند | موضوع |
|---|---|
| [01-getting-started/introduction.md](01-getting-started/introduction.md) | معرفی پروژه، فهرست تکنولوژی‌ها، نمای کلی Solution |
| [01-getting-started/setup-and-run.md](01-getting-started/setup-and-run.md) | پیش‌نیازها، اجرای API، اعمال مایگریشن‌ها، وضعیت docker-compose |
| [01-getting-started/configuration.md](01-getting-started/configuration.md) | ساختار appsettings، کلاس‌های Options، متغیرهای محیطی |
| [02-architecture/overview.md](02-architecture/overview.md) | نمای کلان Clean Architecture و جریان یک درخواست |
| [02-architecture/layers.md](02-architecture/layers.md) | مسئولیت و قواعد وابستگی هر ۷ پروژه + آنتی‌پترن‌ها |
| [02-architecture/cqrs-features.md](02-architecture/cqrs-features.md) | ساختار Feature، Behaviors، Contract/Mapping/Adapter، QueryService |
| [02-architecture/domain-modeling.md](02-architecture/domain-modeling.md) | Aggregate، Entity، ValueObject، Domain Event، Rule، Exception |
| [02-architecture/cross-cutting.md](02-architecture/cross-cutting.md) | Outbox، Interceptorها، قفل توزیع‌شده، Jobها، Health Check، Chaos |
| [03-modules/README.md](03-modules/README.md) | فهرست ۲۲ سند ماژول‌های بیزینسی (کاتالوگ، فروش، کیف پول، اعلان و ...) |
| [04-integrations/README.md](04-integrations/README.md) | فهرست اسناد یکپارچه‌ها و سرویس‌های زیرساختی |
| [04-integrations/payment-gateways.md](04-integrations/payment-gateways.md) | لایه فنی درگاه زرین‌پال، Factory، Mock، nonce و Health Check |
| [04-integrations/elasticsearch.md](04-integrations/elasticsearch.md) | لایه فنی Elasticsearch: DI، ایندکس، Outbox اختصاصی، کلیدشکن |
| [04-integrations/cache-redis.md](04-integrations/cache-redis.md) | Redis، کش، رمزنگاری محتوا، قفل توزیع‌شده، idempotency، ابطال رویدادی |
| [04-integrations/background-jobs.md](04-integrations/background-jobs.md) | فهرست کامل Jobهای پس‌زمینه و Seederها با دوره و قفل هر یک |
| [04-integrations/location.md](04-integrations/location.md) | استان و شهر از API بیرونی مکان |
| [04-integrations/localization.md](04-integrations/localization.md) | فرهنگ‌ها، رشته‌های خطا و کدهای خطای دامنه |
| [05-api/conventions.md](05-api/conventions.md) | قراردادهای سراسری REST: مسیردهی، نسخه‌بندی، پاکت پاسخ، خطا، Swagger |
| [06-testing/testing-strategy.md](06-testing/testing-strategy.md) | ساختار پروژه Tests، TestInfrastructure، اجرای تست‌ها |
| [07-operations/deployment.md](07-operations/deployment.md) | Dockerfile، تحلیل docker-compose، مایگریشن و نکات انتشار |
| [07-operations/security.md](07-operations/security.md) | DataProtection، ماژول Security، گیت‌های استارت، gitleaks و pre-commit |
| [07-operations/security-verification.md](07-operations/security-verification.md) | تأیید خودکار امنیتی، چرخش رازها، بازنویسی تاریخچهٔ Git و چک‌لیست انتشار |
| [07-operations/security-invariants.md](07-operations/security-invariants.md) | ده اصل امنیتی فاز ۶، نگهبان‌های خودکار و بازبینی دوره‌ای |
| [08-appendix/glossary.md](08-appendix/glossary.md) | واژه‌نامه اصطلاحات با ارجاع به کد واقعی و سند اصلی |

## درخت کامل مستندات

```text
docs/
├── README.md
├── 01-getting-started/
│   ├── introduction.md
│   ├── setup-and-run.md
│   └── configuration.md
├── 02-architecture/
│   ├── overview.md
│   ├── layers.md
│   ├── cqrs-features.md
│   ├── domain-modeling.md
│   └── cross-cutting.md
├── 03-modules/            ← اسناد ماژول‌های بیزینسی (فاز ۲ — تکمیل‌شده، ۲۲ سند + فهرست)
├── 04-integrations/       ← یکپارچه‌ها و سرویس‌های زیرساختی (فاز ۳ — ۶ سند + فهرست)
│   ├── payment-gateways.md
│   ├── elasticsearch.md
│   ├── cache-redis.md
│   ├── background-jobs.md
│   ├── location.md
│   └── localization.md
├── 05-api/
│   └── conventions.md
├── 06-testing/
│   └── testing-strategy.md
├── 07-operations/
│   ├── deployment.md
│   ├── security.md
│   ├── security-verification.md
│   └── security-invariants.md
└── 08-appendix/
    └── glossary.md
```

شماره‌گذاری پوشه‌ها با فاصله (۰۱، ۰۲، ۰۳، ۰۵، ۰۶، ۰۷) انجام شده تا افزودن بخش‌های تازه در فازهای بعدی
نیازمند جابه‌جایی یا تغییر نام اسناد موجود نباشد.

## قابلیت‌های فاز ۱ فروشگاه Ledka

قابلیت‌های این بخش در نسخه `5.3.0` (2026-12-22) منتشر شده‌اند. همه قابلیت‌های فاز ۱ پشت Feature Flag در `SharedContracts/FeatureManagement/FeatureFlags.cs` و بخش
`FeatureManagement` قرار دارند. در `Presentation/appsettings.json` (توسعه و تست) روشن و در
`Presentation/appsettings.Production.json` (خارج از مخزن، تنظیم محیط Production) خاموش‌اند؛
`AdminPasskeyRequired` در همه محیط‌ها پیش‌فرض خاموش است.

| قابلیت | Flag | خلاصه | ADR و سند |
|---|---|---|---|
| بازیابی سبد رها‌شده | `AbandonedCartRecovery` | اعلان T+60m، پیامک T+24h (با رضایت)، کد تخفیف T+48h؛ Job پنج‌دقیقه‌ای و سقف هفتگی | [ADR-0002](adr/0002-abandoned-cart-recovery.md)، [cart.md](03-modules/cart.md) |
| برنامه ارجاع | `ReferralProgram` | کد ۸ کاراکتری، پاداش دوطرفه کیف پول پس از اولین سفارش پرداخت‌شده، ضدتقلب و سقف ماهانه | [ADR-0003](adr/0003-referral-program.md) |
| کارت هدیه و اعتبار فروشگاه | `GiftCards` | صدور پس از پرداخت، کد ۱۶ کاراکتری با HMAC، استفاده یک‌باره به کیف پول، ابطال و انقضا | [ADR-0004](adr/0004-gift-cards.md)، [wallet.md](03-modules/wallet.md) |
| PWA و Web Push | `WebPush` | اشتراک Push، کانال WebPush در اعلان‌ها با رعایت ترجیحات و VAPID | [ADR-0005](adr/0005-pwa-web-push.md)، [notifications.md](03-modules/notifications.md) |
| SSR و داده ساختاریافته | — (سمت فرانت‌اند) | میانگین امتیاز و تعداد نظر در محصول عمومی و endpoint اسلاگ‌ها برای sitemap | [ADR-0006](adr/0006-ssr-seo-price-unit.md) |
| پرسش و پاسخ و رسانه نظرات | `ProductQnA` | پرسش/پاسخ با moderation، پاسخ ادمین یا خریدار تأییدشده، رسانه نظر با اسکن ClamAV | [ADR-0007](adr/0007-product-qna-review-media.md)، [reviews.md](03-modules/reviews.md) |
| ورود ادمین با Passkey | `AdminPasskey` / `AdminPasskeyRequired` | WebAuthn با Fido2، چالش یک‌بارمصرف، ثبت فقط با احراز هویت پنج‌دقیقه‌ای، سیاست ورود اجباری | [ADR-0008](adr/0008-admin-passkey.md)، [auth-security.md](03-modules/identity/auth-security.md) |

راهنمای Flagها:

- برای خاموش کردن یک قابلیت، کلید `FeatureManagement:<Flag>` را در محیط مربوط `false` کنید؛ هیچ
  Handler/Job/Endpoint آن قابلیت بدون بررسی flag عمل نمی‌کند و رفتار قبلی سیستم حفظ می‌شود.
- `AdminPasskeyRequired` فقط وقتی روشن شود که همه ادمین‌ها Passkey ثبت کرده باشند؛ ادمین بدون Passkey
  همچنان می‌تواند با OTP وارد شود تا اولین Passkey را ثبت کند و حذف آخرین Passkey در این حالت ممنوع است.
- نمونه متغیرهای محیطی همه قابلیت‌ها در `.env.example` آمده است و مقدار هیچ secret واقعی در مخزن نیست.

## وضعیت فازهای داکیومنت‌سازی

| فاز | دامنه | وضعیت |
|---|---|---|
| ۱ | شروع، معماری، قراردادهای API، تست و عملیات (پوشه‌های ۰۱، ۰۲، ۰۵، ۰۶، ۰۷) | تکمیل‌شده |
| ۲ | ماژول‌های بیزینسی — ۲۲ سند در `03-modules/` | تکمیل‌شده — فهرست کامل در [03-modules/README.md](03-modules/README.md) |
| ۳ | یکپارچه‌ها و سرویس‌های زیرساختی در `04-integrations/` و واژه‌نامه در `08-appendix/` | تکمیل‌شده — همین نسخه |
| ۴ | در این نقشه هنوز تعریف نشده است | — |

مرزبندی موضوعات پابرجاست: هر سند ماژول فقط جزئیات همان ماژول (Aggregateها، Endpointها،
Command/Queryها و قواعد بیزینسی) را دارد؛ قراردادهای سراسری در
[05-api/conventions.md](05-api/conventions.md)، الگوهای مشترک در بخش ۰۲ و لایه فنی سرویس‌های بیرونی
در `04-integrations/` باقی می‌مانند.

## ترتیب پیشنهادی مطالعه

| ترتیب | برای چه کسی | مسیر مطالعه |
|---|---|---|
| ۱ | راه‌اندازی سریع | `introduction.md` → `setup-and-run.md` |
| ۲ | فهم معماری | `overview.md` → `layers.md` → `cqrs-features.md` |
| ۳ | توسعه یک قابلیت | `cqrs-features.md` → `domain-modeling.md` → `05-api/conventions.md` |
| ۴ | کار عملیاتی | `configuration.md` → `07-operations/deployment.md` → `07-operations/security.md` |
| ۵ | زیرساخت و یکپارچه‌ها | `cross-cutting.md` → `04-integrations/cache-redis.md` → `04-integrations/background-jobs.md` → `04-integrations/payment-gateways.md` → `04-integrations/elasticsearch.md` → `08-appendix/glossary.md` |

## قواعد نگارش اسناد

| قاعده | توضیح |
|---|---|
| زبان | فارسی روان؛ نام کلاس، پوشه، مسیر فایل و مسیر API به انگلیسی و داخل `inline code` |
| ساختار | هر سند با یک H1 و سپس خلاصه ۲ تا ۳ خطی آغاز می‌شود |
| صحت | فقط محتوای کد واقعی؛ در صورت نبود شواهد، عبارت «در کد فعلی مشخص نیست» درج می‌شود |
| عدم تکرار | هر موضوع فقط یک سند دارد؛ بقیه اسناد با لینک نسبی به آن ارجاع می‌دهند |
| قالب | Markdown خالص با جدول برای فهرست‌ها؛ بدون HTML و تصویر |
| اعداد | تعداد فایل، Endpoint و مانند آن از فایل‌سیستم استخراج می‌شود، نه از تخمین |

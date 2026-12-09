# راه‌اندازی و اجرا

این سند مسیر عملی اجرای پروژه را روی ماشین توسعه می‌دهد: پیش‌نیازها، آماده‌سازی PostgreSQL،
اعمال مایگریشن‌ها با dotnet-ef و اجرای API. کد روی PostgreSQL اجرا می‌شود و
`docker-compose.yml` هم اکنون PostgreSQL (با digest پین‌شده) بالا می‌آورد و
مایگریشن‌های EF را با `dotnet ef database update` روی دیتابیس تازه اعمال می‌کند؛ جزئیات در
[07-operations/deployment.md](../07-operations/deployment.md) آمده است.

## پیش‌نیازها

| پیش‌نیاز | نسخه / منبع | توضیح |
|---|---|---|
| .NET SDK | `11.0.100` طبق `global.json` (با `rollForward: latestFeature`) | همه پروژه‌ها `net11.0` هستند؛ بدون SDK سازگار، build با خطای SDK مواجه می‌شود |
| PostgreSQL | نسخه‌ای سازگار با Npgsql 11 | سرور اجرا؛ می‌تواند لوکال، Docker یا سرویس ابری باشد |
| Docker | هر engine سازگار با API داکر | برای تست‌های یکپارچه (Testcontainers) لازم است؛ جزئیات در [06-testing/testing-strategy.md](../06-testing/testing-strategy.md) |
| dotnet-ef | `11.0.0` طبق `.config/dotnet-tools.json` | با `dotnet tool restore` نصب می‌شود |

> **docker-compose محلی:** سرویس `db` تصویر `postgres:16-alpine@sha256:...` (digest پین‌شده)
> را با کاربر/رمز/نام پایگاه‌دادهٔ متغیرهای `POSTGRES_USER`/`POSTGRES_PASSWORD`/`POSTGRES_DB`
> (از `.env`، مقادیر نمونه در `.env.example`) بالا می‌آورد؛ سرویس `db-init` پس از سالم‌شدن
> دیتابیس تاریخچهٔ مایگریشن‌های EF را با `dotnet ef database update` اعمال می‌کند
> (`docker/db-init.Dockerfile`) و سرویس `api` رشته‌اتصال Postgres
> (`Host=db;Port=5432;...`) از همان متغیرها می‌سازد. برای اجرای بدون compose،
> گام‌های همین سند کافی است.

## گام ۱: دریافت کد و Build

```bash
dotnet restore
dotnet build API.sln
```

پروژه اجرایی `Presentation` است؛ نقطه ورود `Presentation/Program.cs`.

## گام ۲: آماده‌سازی PostgreSQL و رشته‌های اتصال

تنها `Presentation/appsettings.json` در git ردیابی می‌شود؛ فایل‌های
`appsettings.Development.json` و `appsettings.Production.json` در `.gitignore` هستند
و روی هر ماشین باید محلی ساخته شوند. رشته‌های اتصال لازم:

| کلید | استفاده |
|---|---|
| `ConnectionStrings:DefaultConnection` | اتصال زمان اجرا (`AddPersistence`) |
| `ConnectionStrings:MigrationConnection` | فقط برای `DBContextFactory` هنگام دستورات dotnet-ef |
| `ConnectionStrings:Redis` | Redis کش (وقتی `Cache:UseRedis=true`؛ در غیر این صورت fallback حافظه‌ای فعال می‌شود) |

می‌توان رشته‌های اتصال را به‌جای فایل، با متغیر محیطی (قرارداد `__` در .NET) داد، مثلاً
`ConnectionStrings__DefaultConnection`. هنگام استارت، `ValidateRequiredConfiguration` در
`Presentation/Common/Extensions/ConfigurationValidationExtension.cs` وجود
`DefaultConnection` و کلید JWT (حداقل ۳۲ بایت) و بخش `Storage` را الزامی می‌کند؛ فهرست کامل
بخش‌های تنظیمات در [configuration.md](configuration.md) آمده است.

## گام ۳: اعمال مایگریشن‌ها

اپلیکیشن هنگام استارت **مایگریشن خودکار ندارد** (هیچ فراخوانی `Migrate()`/`EnsureCreated()` در کد اجرایی نیست).
مایگریشن‌ها با dotnet-ef و از طریق `DBContextFactory`
(`Infrastructure/Persistence/Context/DBContextFactory.cs`، که رشته `MigrationConnection` را می‌خواند) اعمال می‌شوند:

```bash
dotnet tool restore

# اعمال مایگریشن‌ها روی دیتابیس
dotnet ef database update --project Infrastructure --startup-project Presentation

# افزودن مایگریشن جدید
dotnet ef migrations add <MigrationName> --project Infrastructure
```

زنجیره مایگریشن‌ها در `Infrastructure/Persistence/Migrations/` نگه‌داری می‌شود (۹ مایگریشن تا نسخهٔ
۴٫۴٫۳)؛ آخرین آن‌ها `DropCartShadowUserId1` است که ستون سایه‌ای بلااستفادهٔ `Carts.UserId1` را حذف
می‌کند (ناوبری `Cart.User` پیش‌تر به‌صورت ضمنی با کلید خارجی دوم ساخته می‌شد؛ ستون واقعی داده‌ها
همیشه `UserId` بوده و ستون سایه‌ای هرگز پر نمی‌شد). برای بررسی هم‌گامی مدل و اسنپ‌شات:

```bash
dotnet ef migrations has-pending-model-changes --project Infrastructure --startup-project Presentation
```

دو فایل SQL دیگر در ریپو برای اعمال اسکیمای به‌روز قابل اتکا نیستند:

| فایل | وضعیت |
|---|---|
| `migrate.sql` (ریشه) | اسکریپت تولیدشده EF برای مایگریشن قدیمی `20260603054724_1` با ۴۲ جدول؛ نسبت به مایگریشن فعلی `20260908041205_1` **قدیمی** است |
| `Presentation/migration.txt` | اسکریپت بازنشانی مخرب (`DROP SCHEMA public CASCADE; CREATE SCHEMA public;`)؛ فقط برای از نو ساختن اسکیمای توسعه |

## گام ۴: اجرای API

```bash
dotnet run --project Presentation
```

طبق `Presentation/Properties/launchSettings.json`، پروفایل‌ها روی HTTP با پورت `44317` و
HTTPS با پورت `44318` تنظیم‌اند. برای بررسی سریع سلامت:

| مسیر | توضیح |
|---|---|
| `GET /` | بدون احراز هویت؛ `{ status: "Healthy", timestamp: ... }` برمی‌گرداند |
| `GET /health/live` و `GET /health/ready` | Health Checkهای liveness/readiness (فهرست چک‌ها در [cross-cutting.md](../02-architecture/cross-cutting.md)) |
| `GET /swagger` | UI سوگر، فقط وقتی `Swagger:Enabled=true` باشد (در Production پیش‌فرض `false`) |

## رفع اشکال اجرای محلی

| نشانه | علت | راه‌حل |
|---|---|---|
| `28P01: password authentication failed for user "postgres"` (و لاگ‌های خطای jobهای پس‌زمینه) | رمز عبور در `ConnectionStrings__*` فایل `.env` با رمز واقعی سرور PostgreSQL محلی یکی نیست؛ برنامه با وجود خطای دیتابیس بالا می‌آید و jobها خطا را تکرار می‌کنند | رمزهای `.env` را با رمز سرور هم‌گام کنید: (۱) اگر PostgreSQL لوکال دارید، یا `.env` را به رمز فعلی آن تغییر دهید یا با دسترسی سوپریوزر رمز را عوض کنید (`ALTER USER postgres PASSWORD '<رمز .env>';`)؛ (۲) یا از دیتابیس compose استفاده کنید (`docker compose up -d db` با `POSTGRES_PASSWORD` همان `.env` و اعمال مایگریشن با سرویس `db-init`). صحت اتصال را پیش از اجرا مستقل بررسی کنید: `psql "Host=localhost;Port=5432;Database=ledka;Username=postgres;Password=<رمز>" -c "select 1"` |
| هشدار `[WRN] LuckyPennySoftware.MediatR.License` | MediatR 14 بدون کلید لایسنس در حالت توسعه/تست مجاز است، در Production الزامی است | در Production مقدار `MediatR__LicenseKey` (بخش `MediatR:LicenseKey`) را در `.env`/secret store تنظیم کنید؛ کد آن را به `AddMediatR` پاس می‌دهد. بدون کلید، رفتار توسعه بدون تغییر می‌ماند |
| هشدار `[WRN] KestrelServer ... developer certificate is not trusted` | گواهی توسعهٔ HTTPS ماشین trust نشده است | `dotnet dev-certs https --trust` را اجرا و تأیید کنید (ممکن است پنجرهٔ UAC نمایش دهد) |
| هشدارهای `[WRN] Microsoft.EntityFrameworkCore.Model.Validation` هنگام استارت | ناهماهنگی مدل EF با پیکربندی‌ها (مثل FK سایه‌ای یا collection بدون comparer) | در نسخهٔ ۴٫۴٫۳ رفع شدند (ستون سایه‌ای `Cart.UserId1`، نبود comparer برای `NotificationPreference.DisabledTypeNames` و navigationهای required به موجودیت‌های فیلترشده). اگر دوباره ظاهر شدند، خروجی هشدار را با `dotnet ef migrations has-pending-model-changes` تطبیق دهید |

## وابستگی‌های اختیاری

Redis و Elasticsearch با فلگ خاموش/روشن می‌شوند و نبودشان اجرا را متوقف نمی‌کند:
`Cache:UseRedis` برای کش/قفل توزیع‌شده/idempotency (fallback حافظه‌ای) و
`Elasticsearch:IsEnabled` برای جست‌وجو (fallbackهای `NoOp*` در `Infrastructure/Search`).
پیامک OTP به API کاوه‌نگار (`Kavenegar:ApiKey`) و پرداخت به زرین‌پال (`Zarinpal` گزینه Sandbox دارد) وصل می‌شود.

## docker-compose محلی

فایل `docker-compose.yml` سه سرویس تعریف می‌کند: `db` (تصویر پین‌شدهٔ
`postgres:16-alpine@sha256:...`، healthcheck `pg_isready`، volume `postgres-data`)،
`db-init` (build از `docker/db-init.Dockerfile`؛ پس از سالم‌شدن `db` با
`dotnet ef database update` مایگریشن‌ها را اعمال می‌کند) و `api` (پورت ۸۰۸۰،
`ASPNETCORE_ENVIRONMENT` پیش‌فرض Production که از `.env` قابل override است). متغیرهای محیطی
(`POSTGRES_USER`، `POSTGRES_PASSWORD`، `POSTGRES_DB` و کلیدهای `.env.example`) از فایل `.env`
خوانده می‌شوند که در ریپو موجود نیست (الگو: `.env.example`). نکات انتشار در
[07-operations/deployment.md](../07-operations/deployment.md) آمده است.

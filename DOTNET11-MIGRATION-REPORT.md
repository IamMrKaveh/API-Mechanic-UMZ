# گزارش مهاجرت پروژه به .NET 11

**تاریخ:** ۲۰۲۶-۱۲-۰۴
**دامنه:** ارتقای کنترل‌شده‌ی `API.sln` از `net10.0` به `net11.0`، بدون Downgrade پکیج‌ها و بدون سرکوب خطاها یا Warningها.

## ۱. وضعیت نهایی

| مورد | وضعیت |
|---|---|
| SDK طبق `global.json` | `11.0.100` با `rollForward: latestFeature` |
| Runtime داخل Image | `Microsoft.NETCore.App 11.0.0` و `Microsoft.AspNetCore.App 11.0.0` |
| Target Framework | هر ۷ پروژه روی `net11.0` |
| EF Core و Provider | `Microsoft.EntityFrameworkCore* 11.0.0` و `Npgsql* 11.0.0` |
| ابزار EF | `dotnet-ef 11.0.0` در `.config/dotnet-tools.json` |
| CI | `DOTNET_VERSION=11.0.x` |
| Docker | SDK و ASP.NET Runtime نسخه‌ی 11 با Digest پین‌شده |
| نوع Publish | Framework-dependent و بدون Trimming |

نسخه‌ی .NET 11 در زمان مهاجرت STS است؛ انتخاب آن بر اساس درخواست صریح پروژه برای استفاده از آخرین Major پایدار انجام شد.

## ۲. تغییرات Dependency و Build

- همه‌ی ارجاع‌های Microsoft/EF/Npgsql مرتبط با Runtime به `11.0.0` ارتقا یافتند.
- `Azure.Identity` به نسخه‌ی پایدار `1.21.0` ارتقا یافت.
- ارجاع اضافی `Microsoft.Extensions.Logging.Abstractions` از `SharedKernel` حذف شد؛ .NET 11 آن را در Framework مشترک فراهم می‌کند و ارجاع صریح هشدار `NU1510` تولید می‌کرد.
- سایر پکیج‌های Third-party بدون Downgrade و بدون ارتقای Major غیرمرتبط حفظ شدند. سازگاری آن‌ها با Restore، Build، Publish و کل Suite اثبات شده است.
- هیچ `NoWarn` یا Suppression سراسری برای پنهان‌کردن خطاها اضافه نشده است.

## ۳. اصلاحات لازم برای .NET 11

| محل | تغییر |
|---|---|
| `Infrastructure/Persistence/Outbox/OutboxProcessor.cs` | `FromSqlInterpolated` به `FromSql` در EF Core 11 تغییر کرد؛ پارامترها همچنان SQL-parameterized هستند |
| تست‌های Persistence | `ExecuteSqlInterpolatedAsync` به `ExecuteSqlAsync` تغییر کرد |
| `RequestPhoneChangeOtpHandlerTests` | Predicateهای Nullable و سازگار با Expression Tree با Helperهای صریح بازنویسی شدند |
| `UserSessionBuilder` | مقدار پیش‌فرض انقضا از همان `now` ورودی ساخته می‌شود و داده‌ی زمانی تست دیگر به ساعت سیستم وابسته نیست |
| CI | گزینه‌ی نامعتبر `--no-connect` از `migrations has-pending-model-changes` حذف شد |
| `Presentation/Dockerfile` | ترکیب نامعتبر `UseAppHost=false` با Single-file حذف و Publish Framework-dependent انتخاب شد |
| `docker/db-init.Dockerfile` | `dotnet tool restore` پیش از اجرای `dotnet ef` اضافه شد |

Publish با Trimming آزمایش شد، اما MVC و تعدادی از Dependencyها هشدارهای `IL2026`/`IL2104` تولید کردند و MVC صراحتاً Trim-safe نیست. برای جلوگیری از حذف Metadata لازم در Runtime، Image نهایی با `SelfContained=false`، `PublishTrimmed=false` و `PublishSingleFile=false` ساخته می‌شود؛ `ENTRYPOINT ["dotnet", "Presentation.dll"]` حفظ شده است.

## ۴. Digest تصاویر

| تصویر | Digest |
|---|---|
| `mcr.microsoft.com/dotnet/sdk:11.0` | `sha256:df45bb838cf806ad4436aac1bf2246187824dd6b87c7c6d08b35238a33a57112` |
| `mcr.microsoft.com/dotnet/aspnet:11.0-alpine` | `sha256:d39b72ad1534fa0faf52b488bffb0762df7ba269d120f0338713d4dda2a41bf5` |

هر دو Digest از Registry رسمی MCR خوانده شدند. `docker/db-init.Dockerfile` و `Presentation/Dockerfile` از Digest یکسان SDK استفاده می‌کنند.

## ۵. نتایج تأیید

| بررسی | نتیجه |
|---|---|
| `dotnet restore API.sln` | موفق برای هر ۷ پروژه |
| `dotnet build API.sln -c Release --no-restore -warnaserror` | موفق؛ **۰ Warning و ۰ Error** |
| `dotnet test Tests/Tests.csproj -c Release --no-build` | **۱۱٬۶۵۷ Passed، ۰ Failed، ۰ Skipped** |
| تست‌های هدفمند `FullyQualifiedName~UserSession` | ۵۰/۵۰ موفق |
| `dotnet ef migrations has-pending-model-changes` | `No changes have been made to the model since the last migration.` |
| `dotnet list API.sln package --vulnerable --include-transitive` | هیچ آسیب‌پذیری شناخته‌شده‌ای در هیچ پروژه‌ای گزارش نشد |
| Publish Framework-dependent | موفق و بدون هشدار ILLink |
| `podman build --format docker --file Presentation/Dockerfile` | موفق؛ `HEALTHCHECK` در Image Inspect حاضر است |
| `podman build --file docker/db-init.Dockerfile` | موفق؛ `dotnet-ef 11.0.0` در Build بازیابی شد |
| Runtime داخل Image | `podman run ... dotnet --list-runtimes` نسخه‌های `11.0.0` را نشان داد |

هیچ Migration جدید EF لازم نبود؛ مدل با Snapshot موجود یکسان است.

## ۶. موارد باقی‌مانده و مرز دامنه

- `xunit 2.9.2` با .NET 11 و هر ۱۱٬۶۵۷ تست سازگار است، اما NuGet آن را Legacy و جانشین آن را `xunit.v3` معرفی می‌کند. Migration به xUnit v3 به‌دلیل تغییرات Lifecycle و API باید یک کار مستقل باشد، نه بخشی از ارتقای Runtime.
- `Polly.Extensions.Http 3.0.0` به‌صورت Transitive از `Microsoft.Extensions.Http.Polly` می‌آید و Legacy اعلام شده است. جایگزینی آن با `Microsoft.Extensions.Http.Resilience` نیازمند تغییر الگوی ثبت Retry/Circuit Breaker و تست جداگانه است.
- دستور `dotnet list API.sln package --outdated` برای چند Third-party نسخه‌ی جدیدتر نشان می‌دهد. نسخه‌های جدید صرفاً به‌دلیل موجود بودن اعمال نشده‌اند؛ سازگاری نسخه‌های فعلی با .NET 11 اثبات شده و ارتقای Majorهای غیرمرتبط عمداً خارج از این Commit است.
- این موارد Deprecation یا فرصت ارتقا هستند، نه خطای سازگاری .NET 11 یا آسیب‌پذیری اثبات‌شده.

## ۷. مستندات مرتبط

- [پیش‌نیازها و اجرا](docs/01-getting-started/setup-and-run.md)
- [فناوری‌های پروژه](docs/01-getting-started/introduction.md)
- [استقرار و Docker](docs/07-operations/deployment.md)
- [استراتژی تست](docs/06-testing/testing-strategy.md)

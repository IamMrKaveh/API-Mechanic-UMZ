# گزارش ممیزی امنیتی پروژه Mechanic.Api (.NET 11)

> وضعیت زیرساخت و نتایج تأیید .NET 11 در [DOTNET11-MIGRATION-REPORT.md](DOTNET11-MIGRATION-REPORT.md) ثبت شده است.

**تاریخ:** ۲۰۲۶-۱۰-۱۸
**دامنه:** بررسی کامل Solution (Application, Domain, Infrastructure, Presentation, SharedKernel, SharedContracts) + پیکربندی (appsettings, Docker, CI) با تمرکز بر OWASP Top 10.
**روش:** بررسی دستی کد مسیرهای حساس + اسکن خودکار الگوهای ناامن (SQL خام، رازهای هاردکد، رمزنگاری ضعیف، deserialization، SSRF، کنترل دسترسی).
**نتیجه کلی:** ۲۶ یافته (۳ بحرانی، ۸ مهم، ۹ متوسط، ۶ کم/اطلاعاتی). چندین سازه امنیتی خوب در پروژه موجود است (فاز ۶) که باید حفظ شود.

### ✅ وضعیت اجرا — فاز ۰ پیاده‌سازی شد (۲۰۲۶-۱۰-۱۸)
- **انتقال رازها به `.env`:** کلید JWT، کلید Kavenegar، کلیدهای S3/ArvanCloud، رشته‌های اتصال PostgreSQL و شماره تلفن ادمین از `appsettings.json` و `appsettings.Development.json` خارج و به فایل **gitignored** `.env` منتقل شدند (الگوی متغیرها با `__` مطابق جدایی سازندهٔ .NET: `Jwt__Key`، `Storage__SecretKey`، `ConnectionStrings__DefaultConnection`، …). قالب commit‌شدهٔ `.env.example` ساخته شد.
- **Fail-closed:** مقدار قبلی هر راز در appsettings جایگزین `""` + کامنت راهنما شد؛ در نبود `.env` اپ با خطای صریح `ValidateRequiredConfiguration` متوقف می‌شود (قبلاً هم این اعتبارسنجی وجود داشت و حالا عملاً کار می‌کند).
- **لودر `.env` بدون وابستگی NuGet:** `Presentation/Common/Configuration/DotEnvLoader.cs` + ۸ تست واحد؛ لودر از cwd به سمت ریشهٔ مخزن بالا می‌رود (app از `Presentation/` اجرا می‌شود) و متغیرهای محیطی واقعی همیشه بر `.env` مقدم هستند.
- **`otp.json`** (لاگ ۳MB یک نشست AI که نسخهٔ کامل `appsettings.Production.json` با اعتبارنامه‌های زندهٔ Supabase در خود داشت) از Git و دیسک حذف شد.
- **`docker-compose.yml`** با `env_file: .env` به زنجیرهٔ متغیرها وصل شد.
- **چرخش اعتبارنامه‌ها و بازنویسی تاریخچهٔ Git طبق تصمیم شما انجام نشد** (مخزن خصوصی؛ بدون نشت تأییدشده). اگر روزی مخزن عمومی یا تیم گسترش پیدا کرد: rotate + `git filter-repo` (حذف `otp.json` و `appsettings.Production.json` از تاریخچه) + gitleaks در pre-commit و CI.
- **تأیید:** Build ۰ خطا/۰ هشدار؛ ۱۱٬۵۲۱ تست پاس (۱۱٬۵۱۳ baseline + ۸ تست جدید)؛ اجرای واقعی اپ با `.env` تأیید شد. کامیت: `fix security progress`.

### ✅ وضعیت اجرا — فاز ۱ پیاده‌سازی شد (۲۰۲۶-۱۰-۱۸)
- **SEC-02 (بحرانی):** روی `POST /wallet/{id}/reject` و `POST /wallet/{id}/mark-paid` صفت `[Authorize(Roles = "Admin")]` اضافه شد + **دفاع در عمق** در هندلرها (`MarkWithdrawalPaidHandler`/`RejectWithdrawalHandler`) با بازگرداندن `Forbidden` اگر فراخوان ادمین نباشد. مسیر درست ادمین (`AdminWalletWithdrawalController`) دست‌نخورده ماند.
- **SEC-03 (مهم):** `GetUserByIdHandler` و `UpdateUserHandler` دیگر به شناسهٔ درخواست اعتماد نمی‌کنند: `ICurrentUserService` تزریق شد و فقط مالک پروفایل یا ادمین مجاز است (بررسی پیش از کوئری → عدم افشای وجود کاربر). الگوی `ServiceResult.Forbidden` از `CancelOrderHandler` کپی شد.
- **SEC-04 (مهم):** اندپوینت ناشناس `GET /admin/discounts/codes/{code}` از کنترلر ادمین حذف و به‌عنوان `GET /api/v{version}/discounts/codes/{code}` به کنترلر احرازویت‌شدهٔ `DiscountsController` منتقل شد (DTO حداقلی همان `DiscountInfoDto` باقی ماند).
- **SEC-05 (مهم):** `SecurityMiddleware` بازنویسی شد: (۱) مسیرهای versioned (`api/v{version}/admin/...`) هم تشخیص داده می‌شوند (قبلاً فقط `/api/admin` بررسی می‌شد که با هیچ مسیر واقعی مطابقت نداشت)؛ (۲) **fail-closed**: لیست سفید تنظیم‌شده ولی خالی ⇒ رد با ۴۰۳ + هشدار؛ (۳) نرمال‌سازی IPv4-mapped IPv6 (`::ffff:x.x.x.x`) برای سازگاری با پروکسی‌ها.
- **تست‌ها:** تست‌های موجود fixture شدند (تغییر رفتار امنیتی، بدون تضعیف assertion) + تست‌های جدید: Forbidden برای غیرادمین/غیرمالک، تست صفت `Roles=Admin` روی دو اکشن، تست‌های مسیر versioned/IPv4-mapped/fail-closed میدلور، تست انتقال‌یافتهٔ endpoint تخفیف.

### ✅ وضعیت اجرا — فاز ۲ پیاده‌سازی شد (۲۰۲۶-۱۰-۱۸)
- **SEC-06 (مهم):** اعتبارسنجی nonce وب‌هوک پرداخت **بی‌قید و شرط** شد (قبلاً پشت فلگ `Payment.Callback.SignatureRequired` بود؛ الگوی issue-at-initiation → callback URL از قبل کامل بود). parametr مسیر `{gateway}` به allowlist (`zarinpal`/`zarinpalsandbox`) تبدیل شد؛ در غیر آن ۴۰۰. میدلور IP در حالت «فلگ روشن + لیست خالی» fail-closed است (۴۰۳ + لاگ خطا). مقادیر production در `.env`/`.env.example` مستند شد: فلگ IP-whitelist روشن + `Zarinpal__AllowedIps` پر.
- **SEC-07 (مهم):** رفرش‌توکن فقط به‌صورت **هش SHA-256** ذخیره و جست‌وجو می‌شود (`RefreshTokenHasher` با مقایسهٔ constant-time؛ `UserSession.RefreshToken` → `RefreshTokenHash`؛ مهاجرت EF `HashRefreshTokenStorage`). مهاجرت ستون قدیمی را حذف می‌کند → نشست‌های موجود باطل و کاربران یک‌بار باید دوباره وارد شوند (پیامد امنیتی مورد نظر).
- **SEC-08 (مهم):** هش OTP با **HMAC-SHA256 با pepper سرور** (`Auth:OtpPepper` از `.env`، حداقل ۱۶ کاراکتر، غیر Present → fail-fast). حملهٔ آفلن کرک ۱۰⁶ حالتِ کد ۶ رقمی با افشای دیتابیس بسته شد.
- **SEC-09 (مهم):** `AuthOptions` برای اولین بار به بخش `Auth` **bind** شد (قبلاً هرگز bind نمی‌شد و همهٔ تنظیمات آن مرده بودند!) و قفل حساب در `VerifyOtpHandler` و `GoogleLoginHandler` اعمال می‌شود: کاربر قفل‌شده → `Forbidden` پیش از هر بررسی؛ کد نامعتبر → `RecordFailedLogin` (پارامتریک از کانفیگ)؛ کد معتبر → پاک‌سازی شمارنده.
- **SEC-10 (مهم):** `ISessionRevocationChecker` + کش ۳۰ ثانیه‌ای (منفی ۱۰ ثانیه) در `OnTokenValidated` از طریق claim `sid` — نشست‌های ابطال‌شده (logout-all، تغییر رمز، ابطال ادمین) ظرف ≤۱۰ ثانیه از کار می‌افتند؛ عمر access token از ۶۰ به ۱۵ دقیقه کاهش یافت.
- **تست‌ها:** ۲۵ تست جدید/به‌روز (nonce بی‌قید‌وشرط، هش رفرش‌توکن، pepper OTP و گاردهایش، قفل حساب، چکر ابطال با کش) + fixture تست‌های موجود.

### ✅ وضعیت اجرا — فاز ۳ پیاده‌سازی شد (۲۰۲۶-۱۰-۱۸)
- **SEC-11 (متوسط):** `ResolveFrontendBaseUrl` دیگر هدر `Origin` خام را دنبال نمی‌کند؛ فقط originهای allow-listشده (`Security:AllowedOrigins` — همان لیست CORS) پذیرفته می‌شوند، وگرنه ریدایرکت به `FrontendUrls:BaseUrl` انجام می‌شود. `SecuritySettings.AllowedOrigins` اضافه شد.
- **SEC-12 (متوسط):** CORS از `AllowAnyHeader/AllowAnyMethod` به لیست‌های صریح رفت (متدها: GET/POST/PUT/DELETE/PATCH؛ هدرها: Content-Type، Authorization، Accept، Origin، X-Requested-With، X-XSRF-TOKEN) — originها همچنان از کانفیگ.
- **SEC-13 (متوسط):** نام فایل آپلود کاملاً سمت سرور تولید می‌شود (GUID + پسوند از allow-list؛ نامعتبر → `.bin`) — نام کلاینت هرگز به کلید S3/URL عمومی نمی‌رسد. در برند نیز پسوند از content-type اعتبارسنجی‌شده مشتق می‌شود (jpeg/png/webp).
- **SEC-14 (متوسط):** `WalletUserResolver` معرفی شد: غیرادمین همیشه به شناسهٔ خودش resolve می‌شود (درخواستِ او نادیده)؛ ادمین می‌تواند کاربر هدف را بدهد؛ «بدون فیلتر» (null) برای کوئری‌های تجمعی ادمین حفظ شد. در ۶ هندلر کیف پول اعمال شد.
- **SEC-15 (متوسط):** آی‌پی تهی دیگر rate limit را دور نمی‌زند؛ در باکت مشترک `rl_ip_unknown` با سقف تشدیدشدهٔ ۳۰ در دقیقه قرار می‌گیرد. (کلیدهای global عمداً حفظ شد — امن‌تر از کلید per-endpoint.)
- **SEC-16 (متوسط):** `[AllowAnonymous]` از `notifications/unread-count` حذف شد.
- **تست‌ها:** ۹ تست جدید (۲ ریدایرکت origin، ۵ resolver، ۲ S3) + به‌روزرسانی تست‌های متأثر (CORS بدون wildcard، bucket ناشناس، عدم AllowAnonymous، نام سمت سرور). مسیرهای export/pending کیف پول برای هدف نامعتبر به‌جای DomainException مقدار `Unauthorized` برمی‌گردانند (دقیق‌تر).

### ✅ وضعیت اجرا — فاز ۴ پیاده‌سازی شد (۲۰۲۶-۱۰-۱۸)
- **SEC-17 (کم):** `Presentation/appsettings.Development.json` از Git خارج شد (در `.gitignore` نگهبان صریح اضافه شد) و همهٔ مقادیر حساس داخلش (`Jwt:Key`، `Kavenegar:ApiKey`، `ConnectionStrings:*`، `Elasticsearch:Password`) خالی ماند؛ برای محیط محلی `.env` یا `dotnet user-secrets` استفاده می‌شود. `appsettings.Production.json` از فاز ۰ gitignored است.
- **SEC-18 (کم):** `docker-compose.yml` اصلاح شد: `dockerfile: Presentation/Dockerfile` (مسیر قبلی `MainApi/Dockerfile` وجود نداشت)؛ `ASPNETCORE_ENVIRONMENT=${ASPNETCORE_ENVIRONMENT:-Production}` با امکان override از `.env`؛ `Encrypt=True` برای اتصال دیتابیس با توضیح صریح دربارهٔ `TrustServerCertificate` (فقط گواهی self-signed کانتینر محلی و الزام CA معتبر در استقرار واقعی)؛ انتظار سلامت دیتابیس (`condition: service_healthy`) برای `db-init` و `api`؛ رمز `sqlcmd` از طریق `SQLCMDPASSWORD` (نه `-P`) تا در process list دیده نشود. `Presentation/Dockerfile` نیز بازنویسی شد: restore چندپروژه‌ای، publish واقعی `Presentation.csproj`، healthcheck روی `/health/live` و نام DLL درست.
- **SEC-19 (کم):** رشته‌های اتصال production دیگر در هیچ فایل ردیابی‌شده‌ای وجود ندارند (حذف `otp.json`/`appsettings.Production.json` در فاز ۰)؛ قالب `.env.example` تنها اتصال localhost دارد و `.env` واقعی gitignored است. تأیید TLS سرویس‌های ابری به چک‌لیست استقرار فاز ۵ منتقل شد.
- **SEC-20 (کم):** `AllowedHosts` از `*` به `ledka-co.ir;www.ledka-co.ir;api.ledka-co.ir;localhost;127.0.0.1` محدود شد (دفاع در برابر Host header injection).
- **SEC-21 (کم):** `SendOtpHandler` دیگر `TimeSpan.FromMinutes(2)` هاردکد ندارد: طول و عمر OTP از `Auth:OtpLength` و `Auth:OtpExpirationMinutes` خوانده می‌شود. کلاس مردهٔ `OtpOptions` (که هرگز با مقادیر واقعی هم‌خوان نبود) حذف و `AuthOptions` منبع واحد شد؛ `ConfigController` همان مقادیر را به کلاینت گزارش می‌کند.
- **SEC-22 (کم/اطلاعاتی):** `CloseTicketRequest` (مرده و حاوی `IsAdmin` از سمت کلاینت) حذف شد؛ `GetTicketQuery` دیگر `RequestingUserId`/`IsAdmin` را در payload نمی‌پذیرد و `GetTicketHandler` هویت را از `ICurrentUserService` می‌خواند: فقط مالک یا ادمین مجاز است (تست: بدون claim → `Forbidden`).
- **SEC-23 (اطلاعاتی):** `MockGatewayController` مقادیر ورودی (`orderId`) را با `HtmlEncoder` برای context متن و attribute انکود می‌کند و همچنان فقط در Development قابل دسترسی است.
- **SEC-24 (اطلاعاتی):** ثبت‌نام «اول OTP» به‌عنوان تصمیم طراحی محصول در `SendOtpHandler` مستند شد (پاسخ یکسان، بدون افشای وجود شماره).
- **SEC-25 (اطلاعاتی):** `ValidateInitialAdmin` در استارت اضافه شد: اگر `InitialAdmin:PhoneNumbers` در Production پر باشد، هشدار عملیاتی لاگ می‌شود (لیست در `appsettings.json` خالی است و از env تأمین می‌شود).
- **تست‌ها/تأیید:** `dotnet build -c Release` با ۰ خطا/۰ هشدار؛ ۱۱٬۵۵۵ تست (۱۱٬۵۲۱ baseline فاز ۳ + ۳۴ تست جدید/به‌روزشده). تست‌های جدید/به‌روزشده: عمر OTP از کانفیگ، هویت تیکت از claims، `ConfigController` بدون `OtpOptions` و fixture شدن `PaymentService` پس از حذف `IFeatureManager` غیرضروری.
- **بستن حفرهٔ باقی‌ماندهٔ SEC-22 (تکمیل ۲۰۲۶-۱۰-۲۵):** `GetTicketDetailsQuery` هنوز پرچم `IsAdmin` را در payload حمل می‌کرد و هندلر آن را مستقیم به `TicketDomainService.ValidateUserAccess` می‌داد — یعنی نقش از مسیر درخواست می‌آمد، نه از principal احرازشده. پرچم از رکورد کوئری **حذف** شد و هندلر نقش را از `ICurrentUserService.IsAdmin` (claims) می‌خواند؛ هر دو کنترلر (`AdminTicketsController`/`TicketsController`) به‌روز شدند. رفتار: ادمین (بر اساس claim) به هر تیکتی در هر دو مسیر دسترسی دارد، مشتری فقط تیکت خودش. سه تست جدید: ادمین بر اساس claim،_denied غیرادمین بر اساس claim، و invariant تأییدی که کوئری هیچ پرچم نقش/کاربری حمل نمی‌کند.
- **نظافت `.gitignore` (SEC-17):** قاعدهٔ متناقض `!appsettings.Development.json` حذف شد (قاعدهٔ بعدی آن را ignore می‌کرد و باقی‌ماندنش گمراه‌کننده بود). وضعیت نهایی: `appsettings.Development.json` همچنان gitignored است و فقط `appsettings.json` ردیابی می‌شود.
- **رفع build شکستهٔ HEAD (پیش‌زمینه، جدا از امنیت):** کامیت‌های قبلی کانستراکتور background jobها را به DI-scope بازآرایی کرده بودند (حذف پارامتر `IDistributedLock`) ولی ۱۲ فایل تست به‌روز نشده بودند و **Solution در HEAD کامپایل نمی‌شد** (۲۵ خطا). تست‌ها اصلاح شدند: آرگومان lock حذف و خود lock در scope provider ثبت شد (همان‌طور که job در runtime از scope می‌گیرد). بدون این اصلاح، هیچ‌کدام از تست‌های امنیتی قابل اجرا نبود.

### ✅ وضعیت اجرا — فاز ۵ پیاده‌سازی شد (۲۰۲۶-۱۰-۱۸)
- **ابزار تأیید یک‌فرمانی:** `scripts/security/verify-security.ps1` هفت بررسی را پشت‌سرهم اجرا می‌کند (hygiene مخزن، placeholderهای appsettings، `dotnet build -warnaserror`، کل تست‌ها، `dotnet list package --vulnerable`، `gitleaks dir`، `gitleaks git`) و با جدول PASS/FAIL/PENDING و کد خروج غیرصفر در شکست تمام می‌شود. نسخهٔ gitleaks (`8.30.1`) با SHA-256 رسمی پین و در صورت نبود به‌صورت خودکار دانلود/اعتبارسنجی می‌شود. گزینهٔ `-FailOnHistoricalSecrets` برای گیت انتشار اضافه شد.
- **CI واقعی (نقص جدی قبلی):** `.github/workflows/ci.yml` یک **فایل اکسل خراب** بود (۶٬۱۸۵ بایت با امضای `PK` در commit «phase 0 complete») و بنابراین هیچ CI‌ای وجود نداشت. با workflow چهار-جابی جایگزین شد: `secret-scan` (gitleaks روی بازهٔ commitهای push/PR، blocking)، `secret-history-scan` (کل تاریخچه، هفتگی/دستی)، `build-test` (`dotnet build -warnaserror` + کل تست‌ها روی runner دارای Docker) و `dependency-audit` (شکست در صورت بستهٔ آسیب‌پذیر). `.github/dependabot.yml` هم برای NuGet/Actions/Docker اضافه شد.
- **gitleaks:** `.gitleaks.toml` بازنویسی شد. نسخهٔ قبلی با lookahead (`(?!...)`) روی موتور RE2 با `MustCompile` **کرش می‌کرد** و عملاً هرگز کار نمی‌کرد. اکنون ۹ قاعدهٔ پروژه‌ای (کلید JWT لو‌رفته، کلیدهای ابر آروان، کاوه‌نگار، MerchantId زرین‌پال، پسورد در رشتهٔ اتصال، URI پستگرس، ردیابی `appsettings.Production/Staging.json` و `otp.json`) با allowlistهای دقیق و بدون تضعیف قواعد پیش‌فرض. اسکن درخت کاری روی «فایل‌های قابل commit» (tracked + untracked غیر ignore) انجام می‌شود تا رازهای محلی gitignored نویز نسازند.
- **pre-commit:** `.githooks/pre-commit` نسخه‌بندی‌شده + `scripts/security/install-git-hooks.ps1` (بدون نیاز به pre-commit یا Go): ابتدا فایل‌های `.env`/`appsettings.Production.json`/`otp.json` را مسدود می‌کند، سپس gitleaks و در نبود آن `scripts/security/scan-secrets.ps1` (اسکنر PowerShell بدون وابستگی) را روی staged diff اجرا می‌کند. `.pre-commit-config.yaml` نیز به gitleaks v8.30.1 و hook مسدودسازی فایل‌های محیطی به‌روز شد. هر دو مسیر با یک راز جعلی آزمون شدند و commit را بلاک کردند.
- **چرخش رازها و بازنویسی تاریخچه:** رویهٔ گام‌به‌گام در `docs/07-operations/security-verification.md` + اسکریپت `scripts/security/purge-git-history.ps1` (پیش‌فرض dry-run، بکاپ `git bundle`، حذف مسیرهای لو‌رفته و redaction خودکار مقادیری که gitleaks گزارش می‌کند، بدون چاپ راز). این دو مرحله در **۲۰۲۶-۱۰-۲۰ اجرا شدند**: کلید JWT و OTP Pepper در `.env` چرخش کردند، تاریخچه بازنویسی شد و `gitleaks git` از ۱۵۰ یافته به صفر رسید (force-push روی remote باقی است — بخش «وضعیت نهایی»).
- **گیت‌های استارت Production (`ValidateProductionHardening`):** رد کلید JWT با الگوی لو‌رفته (SEC-01)، الزام `Auth:OtpPepper` ≥۱۶ کاراکتر (SEC-08)، رد `AllowedHosts: *` (SEC-20)، الزام `Security:AdminIpWhitelist` و `Security:AllowedOrigins` غیرخالی و بدون wildcard (SEC-05/11/12)، اجبار `Payment.Callback.IpWhitelistRequired=true` + `Zarinpal:AllowedIps` غیرخالی (SEC-06) و هشدار برای `InitialAdmin` پر و `Swagger:Enabled=true`. همهٔ مشکلات یک‌جا گزارش می‌شوند. ۸ تست جدید (۲۹ تست در `ConfigurationValidationExtensionTests`).
- **زیرساخت تست:** `PostgresContainerFixture` ساخت lazy کانتینر را داخل `InitializeAsync` برد تا نبود Docker به «skip» تبدیل شود، نه خطای ساخت fixture (قبلاً ۱٬۵۳۱ تست در ماشین بدون Docker به‌صورت error شکست می‌خوردند).
- **اسناد:** `docs/07-operations/security-verification.md` جدید (تأیید، چرخش، بازنویسی تاریخچه، چک‌لیست انتشار، نگهداری مستمر)؛ `security.md` و `deployment.md` با واقعیت جدید (Dockerfile/compose فاز ۴، گیت‌های استارت، gitleaks v8.30.1) هم‌راستا شدند و فهرست `docs/README.md` تمدید شد.
- **نتایج تأیید (اجرای واقعی):** build با `-warnaserror` PASS (۰ خطا/۰ هشدار)؛ ۱۱٬۵۶۵ تست (۱۰٬۰۳۴ پاس + ۱٬۵۳۱ اسکیپ دیتابیسی بدون Docker؛ در CI دارای Docker همه اجرا می‌شوند)؛ هیچ بستهٔ آسیب‌پذیر NuGet؛ `gitleaks dir` صفر یافته؛ `gitleaks git` در آن زمان ۱۵۰ یافتهٔ تاریخی بود که پس از بازنویسی تاریخچه (۲۰۲۶-۱۰-۲۰) به صفر رسید.
- **اقدامات دستی باقی‌مانده:** چرخش کلیدهای سرویس‌های بیرونی (Supabase/Arvan/Kavenegar) در داشبورد خودشان و force-push تاریخچهٔ بازنویسی‌شده؛ بقیهٔ اقلام در ۲۰۲۶-۱۰-۲۰ انجام شدند.

### ✅ وضعیت اجرا — فاز ۶ پیاده‌سازی شد (۲۰۲۶-۱۰-۱۸)
- **نگهبان‌های خودکار ده اصل:** ۳۱ تست در `Tests/Security/` هر نقطهٔ قوت را به یک assertion تبدیل کرد (BCrypt work factor ۱۲، CSPRNG + pepper برای OTP، کوکی `__Host-refresh` و Anti-forgery، هدرهای امنیتی با nonce، pin شدن HS256 و ClockSkew ۳۰ ثانیه، AES-GCM با تشخیص دستکاری و nonce یکتا، مبلغ سمت سرور) و ۳ تست تکمیلی در مجموعه‌های موجود (۲ برای AES-GCM، ۱ برای مبلغ پرداخت).
- **اسکن منبع (`SourceHygieneInvariantsTests`):** هفت نگهبان روی کد production: نبود MD5/SHA1/3DES/`BinaryFormatter`/`new Random`، نبود SQL خامِ interpolateشده، نبود wildcardهای CORS، استفاده از `Connection.RemoteIpAddress` (و نه `X-Forwarded-For`) در rate limit، نبود لاگ راز/هدر Authorization، وابسته نبودن nonce وب‌هوک به فلگ، و نبود `[AllowAnonymous]` روی unread-count.
- **نقص کشف‌شده و رفع‌شده:** `EnableNonce`/`EnableCoop`/`EnableCoep`/`EnableCorp` پیش‌فرض `false` بودند و در `appsettings.json` تنظیم نشده بودند؛ یعنی CSP nonce و COOP/COEP/CORP — که فاز ۶ به‌عنوان قوت موجود فهرست کرده بود — در عمل ارسال نمی‌شدند. اکنون در بخش `SecurityHeaders` فعال شده‌اند و `SecurityHeadersInvariantsTests` ارسال واقعی چهار هدر و nonce یکتا در هر درخواست را تأیید می‌کند.
- **قفل پیکربندی:** `SecurityConfigurationInvariantsTests` وضعیت commit‌شده را نگه می‌دارد: بدون راز زنده در appsettings، `AllowedHosts` بدون `*`، whitelist ادمین و originهای مجاز غیرخالی/بدون wildcard، `EnableMockGateway=false` و روشن بودن فلگ امضای وب‌هوک.
- **گیت اجرایی:** `scripts/security/verify-security.ps1` بررسی مستقل «security invariants (phase 6)» گرفت (فیلتر `Tests.Security.*`) که پیش از کل تست‌ها اجرا می‌شود؛ CI هم با اجرای کل مجموعه هر تضعیف را قرمز می‌کند.
- **بازبینی دوره‌ای:** سند `docs/07-operations/security-invariants.md` (ده اصل + نگهبان + پروتکل تغییر + چک‌لیست هر ۶ ماه) و قالب Issue `.github/ISSUE_TEMPLATE/security-review.md`؛ لینک‌ها در `security.md` و `docs/README.md` اضافه شد.
- **تأیید:** build با `-warnaserror` (۰ خطا/۰ هشدار)؛ ۳۴ تست جدید فاز ۶ پاس (۳۱ در `Tests.Security` + ۳ تکمیلی)؛ کل تست‌ها ۱۱٬۵۹۹ مورد (۱۰٬۰۶۸ پاس + ۱٬۵۳۱ اسکیپ دیتابیسی بدون Docker) بدون رگرسیون؛ `verify-security.ps1` با گیت جدید «security invariants (phase 6)» پاس می‌شود.

### ✅ وضعیت اجرا — PAY-01 رفع شد: Sandbox در Production (۲۰۲۶-۱۲-۰۴)
- **پیکربندی Fail-Closed:** پیش‌فرض `UseSandbox=true` حذف شد و مقدار آن Nullable/اجباری است. مقدار tracked و `.env.example` اکنون `false` است؛ `PaymentGateway:DefaultGateway` نیز `Zarinpal` است. Sandbox فقط با Opt-in صریح Development فعال می‌شود.
- **گیت استارت Production:** نبود یا روشن بودن `Zarinpal:UseSandbox` رد می‌شود. `MerchantId` باید GUID معتبر ۳۶ کاراکتری و غیرصفر باشد و `ApiBaseUrl`/`StartPayBaseUrl` نباید میزبان Sandbox داشته باشند (PAY-01).
- **بستن مسیرهای فرار:** انتخاب صریح `ZarinpalSandbox` در حالت Live در Factory رد می‌شود. روش Sandbox دیگر به پرداخت واقعی Alias نمی‌شود و فقط با Sandbox فعال Seed می‌شود. Resume URL از درگاه ذخیره‌شده‌ی تراکنش ساخته می‌شود.
- **سیاست تراکنش‌های قدیمی:** Resume/Verify تراکنش Sandbox در حالت Live به `MarkAsSuccess`/`MarkAsPaid` یا Credit کیف پول نمی‌رسد. حتی رکورد `Successful` سندباکس نیز نمی‌تواند سفارش هنوز پرداخت‌نشده را Paid کند؛ موارد قدیمی برای انقضا یا بازبینی باقی می‌مانند.
- **Health Check:** حالت Production + Sandbox پیش از Cache یا تماس HTTP به `Degraded` می‌رسد؛ یک `Healthy` کش‌شده یا خطای شبکه دیگر Misconfiguration را پنهان نمی‌کند.
- **تست و تأیید:** ۲۸ تست جدید برای Options، Startup، Factory، Seeder/Resolver، Resume/Verify، Wallet، Health و Invariantهای پیکربندی اضافه شد. Build با `-warnaserror` بدون Warning/Error؛ **۱۱٬۶۸۵ تست موفق، صفر Failed و صفر Skipped**. Build کانتینر با .NET 11 نیز موفق است.
- **اسناد:** راهنمای Configuration، Payment Gateway، Payments، Background Jobs، Deployment، Security Verification و Security Invariants به‌روز شدند.
- **کامیت مبنا:** `96f7640b fix(payment): prevent sandbox payments in production`.

### ✅ وضعیت اجرا — PAY-02 رفع شد: Reconciliation و خطاهای موقت (۲۰۲۶-۱۲-۰۴)
- **تفکیک خطاها:** شبکه/Timeout/Deserialize و `-12/-52` به `TransientGatewayException` و ردهای قطعی تجاری به `PermanentGatewayException` تبدیل شدند. کد ناشناخته Failed خودکار ایجاد نمی‌کند.
- **Reconciliation:** خطای موقت Pending می‌ماند و Run بعدی Retry می‌شود؛ فقط رد قطعی تجاری به Failed می‌رسد. `100/101 + RefId>0` به Success می‌رسد و `100/101 + RefId≤0` به Manual Review می‌رود.
- **صف بازبینی پایدار:** `MarkAsNeedsManualReview` وضعیت را Pending نگه می‌دارد و پرچم بازبینی دستی (اکنون `RequiresManualReview`) جلوی Reconciliation/Callback/Expiry را می‌گیرد. Saga به `RequiresManualReconciliation` می‌رود و رکوردهای Failed قبلی فقط به Manual Review برمی‌گردند، نه Success خودکار.
- **Callback و Wallet:** موفقیت بدون RefId به `MarkAsPaid` یا Credit کیف پول نمی‌رسد و Authority دیگر جای RefId قرار نمی‌گیرد. متد Inquiry در مستندات زرین‌پال `ref_id` ندارد، بنابراین بازیابی قطعی شناسه وعده داده نمی‌شود.
- **تست و تأیید:** ۱۳ تست جدید برای Retry، Permanent/Transient/Unknown errors، Manual Review، رکوردهای Failed قبلی و Wallet اضافه شد. ۱۳۰ تست هدفمند و سپس **۱۱٬۶۹۸ تست موفق، صفر Failed و صفر Skipped** روی .NET 11 تأیید شدند.
- **اسناد:** Background Jobs، Payment Gateways، Payments و همین گزارش به‌روز شدند.
- **کامیت مبنا:** `ee97f9ff fix(payment): preserve pending transactions on transient gateway errors`.

### ✅ وضعیت اجرا — INV-01 رفع شد: Rollback رزرو و Mismatch (۲۰۲۶-۱۲-۰۵)
- **محاسبه‌ی خالص:** `GetOutstandingReservationQuantity` اکنون Reservation منهای Release و Commit را برای همان Reference محاسبه می‌کند. Release و Confirm دیگر به کل `ReservedQuantity` یا رزرو سفارش دیگر تکیه ندارند و Commit مکرر موجودی را دوباره کم نمی‌کند.
- **Expiry:** هر Reference در هر Run فقط یک بار rollback می‌شود. Query حداکثر ۱۰۰ مرجع را به‌ترتیب آخرین تلاش آزادسازی انتخاب می‌کند و Release/Commit برای واریانت نامحدود نیز ثبت می‌شود، بنابراین رزرو نامحدود و تکراری دیگر بی‌پایان نمی‌ماند.
- **Mismatch:** کاهش اجباری موجودی ممنوع است. ناسازگاری `ReservedQuantity` با Ledger به `Inventory.ReservationMismatch` و رویداد `ReservationReviewRequired` همراه Audit تبدیل می‌شود و در انتخاب بعدی کنار گذاشته می‌شود. ریشه‌ی محتمل: داده‌ی قدیمی، Release/Commit ناقص یا باگ آزادسازی تکراری قبلی؛ علت دقیق هر رکورد باید در بازبینی مشخص شود.
- **تست‌ها:** ۷ تست جدید/به‌روزشده برای Reference رقابتی، Multi-Variant، Unlimited، Commit مکرر، Mismatch و ۱۰۱ مرجع اضافه شد. هر ۲۲۶ تست هدفمند و سپس **۱۱٬۷۰۵ تست موفق، صفر Failed و صفر Skipped** روی .NET 11 سبز شدند.
- **مستندات:** `docs/03-modules/inventory.md` و `docs/04-integrations/background-jobs.md` به‌روز شدند.
- **کامیت مبنا:** `4cd6ebe0 fix(inventory): make reservation rollback reference-safe and review-aware`.

### ✅ وضعیت اجرا — CHK-01 رفع شد: Checkout و Idempotency (۲۰۲۶-۱۲-۰۷)
- **تأیید ریشه پیش از اصلاح:** `CheckoutFromCartCommand` فقط `IIdempotentCommand` بود و `TransactionBehavior` کل جریان را یک تراکنش می‌کرد. `ZarinPalCheckoutPaymentStrategy.ExecuteAsync` داخل همان تراکنش `IPaymentService.InitiatePaymentAsync` و HTTP درگاه را پس از رزرو انجام می‌داد. `IdempotencyBehavior.RunAsync` نیز هر پاسخ را با TTL ۲۴ ساعته ذخیره می‌کرد. `TransientFailureException` و `lock_timeout` در کد وجود ندارند؛ به‌جای افزودن Timeout، I/O از تراکنش خارج شد.
- **کش نهایی و Retry:** فقط موفقیت و شکست قطعی تجاری کش می‌شود. `ExternalService`, `Infrastructure`, `Unexpected`, `RateLimitExceeded`, `ConcurrencyConflict` و استثناهای موقت/همزمانی کش نمی‌شوند. شکست موقت پس از برطرف شدن خطا با همان کلید موفق می‌شود و شکست قطعی از کش تکرار می‌شود.
- **رفع واقعی Cache Serialization:** تست round-trip نشان داد `ServiceResult<T>` هنگام شکست از getterِ `Value` استثنا می‌پرتد و هنگام بازیابی سازنده‌ی قابل‌استفاده ندارد. سازنده‌های JSON و نگاشت `ValueOrDefault` اضافه شد؛ بنابراین کش قبلی فقط برای DTOهای ساده کار می‌کرد و برای Checkout واقعاً قابل بازیابی نبود.
- **تراکنش‌های کوتاه:** Command به `IManualTransactionRequest` تغییر کرد. مسیر Wallet/COD و سفارش رایگان اتمی باقی ماند. برای زرین‌پال مثبت، تراکنش اول سفارش Pending و رزرو را Commit می‌کند؛ `InitiatePaymentGatewayAsync` بیرون تراکنش اجرا می‌شود و تراکنش دوم با همان TransactionId و مبلغ سمت سرور Authority را ثبت می‌کند. Complete با یک Authority فقط یک ردیف می‌سازد.
- **جبران و سفارش رهاشده:** شکست درگاه یا ثبت Authority به تراکنش جبرانی جدا و idempotent می‌رود: رزرو آزاد و سفارش با دلیل اختصاصی لغو می‌شود. Retry فقط همین دلیل لغو را به Pending برمی‌گرداند و رزرو تازه می‌گیرد؛ سفارش و کلید دوم ساخته نمی‌شود. ChangeTracker پس از Rollback پاک می‌شود تا وضعیت رول‌بک‌شده به جبران نشت نکند.
- **Authority یتیم:** در شکست تراکنش دوم هیچ Payment موفق یا Credit ثبت نمی‌شود. Authority در رکورد `Failed` با پیام `Reconciliation:` حفظ می‌شود و `PaymentReconciliationJob` آن را Verify می‌کند؛ موفقیت واقعی درگاه فقط به Manual Review می‌رسد، نه Success خودکار.
- **تست‌ها:** ۱۶ تست Behavior/Serialization، تست‌های Strategy/Orchestrator برای مرز تراکنش، Retry، جبران و Recovery، و ۳ تست PostgreSQL برای Authority idempotent، Rollback هنگام ConcurrencyFailure و Race یک IdempotencyKey اضافه/به‌روز شد. مجموع هدفمند **۳۸۱ تست موفق، صفر Failed و صفر Skipped** و سپس کل Suite با **۱۱٬۷۲۱ تست موفق، صفر Failed و صفر Skipped** روی .NET 11 سبز شد.
- **مستندات:** `docs/03-modules/orders.md`, `docs/03-modules/payments.md`, `docs/02-architecture/cqrs-features.md`, `docs/04-integrations/cache-redis.md` و `docs/04-integrations/payment-gateways.md` به‌روز شدند.
- **کامیت مبنا:** `7ea240ea fix(checkout): isolate gateway IO and make retries idempotent`.

### ✅ وضعیت اجرا — WAL-01 رفع شد: انقضای درخواست کسر کیف پول (۲۰۲۶-۱۲-۰۷)
- **تأیید ریشه:** `Wallet.ApproveDebitRequest` در شاخه انقضا `MarkExpired` و `ReleaseReservationInternal` را اجرا و سپس `WalletDebitRequestExpiredException` پرتاب می‌کرد؛ نتیجه نهایی به Rollback در `TransactionBehavior` وابسته بود. `WalletDebitRequestExpiryJob` وجود نداشت و فقط رزرو توسط `WalletReservationExpiryJob` آزاد می‌شد.
- **Approve بدون تغییر:** شاخه انقضا دیگر هیچ تغییری در وضعیت، رزرو، `UpdatedAt` یا رویداد ندارد و پیام صریح «مهلت پاسخ…» می‌دهد. وضعیت `Expired` پس از Job نیز همان Exception/پیام را دارد. تست قدیمی که این رفتار ناقص را با انتظار `Expired + Released` قفل کرده بود به «بدون Mutation» اصلاح شد، چون ذخیره تغییرات وابسته به Rollback بود و مستقیماً با قاعده دستور ناسازگار بود.
- **Job مستقل و Idempotent:** `WalletDebitRequestExpiryJob` و `WalletDebitRequestExpiryOptions` اضافه شدند. دوره، TTL و Batch از `WalletDebitRequestExpiry` خوانده می‌شوند. هر درخواست Scope و تراکنش مستقل و قفل `wallet:{userId}` دارد؛ وضعیت Pending و انقضا پیش از Save دوباره بررسی می‌شود. اجرای دوم no-op است و رزرو با `WalletReservationExpiryJob` یا Release قبلی دوبار آزاد نمی‌شود.
- **کاربر غیرفعال:** Query و بارگذاری Job از `IgnoreQueryFilters` استفاده می‌کند تا تسویه درخواست کاربر غیرفعال متوقف نشود. ایراد ۶ همین وابستگی را به‌صورت سراسری و با سیاست Application حل می‌کند.
- **Reject/Cancel:** `CancelWalletDebitCommand` در کد وجود ندارد؛ Cancel متد دامنه است. تصمیم صریح: اگر زمان گذشته ولی Job هنوز Pending را نبسته باشد، Reject/Cancel تسویه مجاز است و رزرو را یک‌بار آزاد می‌کند؛ پس از Expired شدن، وضعیت نهایی است و Approve فقط پیام مهلت می‌دهد.
- **رفتار پیداشده در Regression:** تست PostgreSQL نشان داد `WalletRepository.Update` ریشه را Modified می‌کند اما Owned `Balance` صراحتاً Modified نمی‌شود؛ وضعیت Approved ذخیره می‌شد و مبلغ ثابت می‌ماند. اکنون Balance نیز Modified می‌شود و کسر واقعی همراه وضعیت ثبت می‌شود.
- **تست‌ها:** تست دامنه و Handler برای عدم Mutation، Job دوم no-op، کاربر غیرفعال، Approve قبل/بعد Job، Reject/Cancel فعال و منقضی، و Release قبلی اضافه شد. هر **۱٬۶۰۰ تست Wallet** و سپس کل Suite با **۱۱٬۷۳۲ تست موفق، صفر Failed و صفر Skipped** سبز شد.
- **مستندات:** `docs/03-modules/wallet.md`, `docs/04-integrations/background-jobs.md` و `docs/01-getting-started/configuration.md` به‌روز شدند.
- **کامیت مبنا:** `edec207b fix(wallet): expire debit requests without mutating approvals`.

### ✅ وضعیت اجرا — WAL-02 رفع شد: فیلتر مالک، قفل و Fix-up (۲۰۲۶-۱۲-۰۷)
- **تأیید ریشه:** فیلتر `Owner.IsActive` در سه Configuration وجود داشت. `GetByUserIdForUpdateAsync` فقط Include و بازنویسی `xmin` انجام می‌داد و `FOR UPDATE` نداشت. Release برای نبود Wallet/Reservation مقدار Success می‌داد و Approve/Reject برای DebitRequests به EF fix-up وابسته بود. `CancelWalletDebitCommand` وجود ندارد؛ بنابراین تغییر Handler فقط Approve/Reject و پوشش Cancel در دامنه/Repository است. در وضعیت نهایی ۱۴ Handler در Application و یک مصرف در `WalletCheckoutPaymentStrategy` از متد استفاده می‌کنند؛ نام متد حفظ شده چون اکنون واقعاً قفل دارد و همه‌ی ارجاع‌ها با قرارداد جدید سازگارند.
- **سیاست Application:** فیلترها حذف شدند و `WalletOwnerActivityPolicy` با `IUserRepository` اضافه شد. Credit/Debit/RequestDebit/Withdrawal/TopUp/Transfer/Approve/Checkout برای User غیرفعال رد می‌شود. Release/Expiry/Reject/Cancel/Display/Refund و تسویه‌های قبلی مجاز است. Wallet تجمیدشده با User غیرفعال یکسان نیست و Auto-Unfreeze ادمین حفظ شد. `includeInactiveUsers=false` نیز به Predicate در `WalletQueryService` منتقل شد.
- **Release صریح:** نبود Wallet یا Reservation به `NotFound` و `WalletReservationNotFoundException` تبدیل شد. Reservation قبلاً Released همچنان no-op و بدون رویداد دوم است. تست‌های قدیمی که Success بی‌صدا را قفل کرده بودند با رفتار امن جدید به‌روز شدند.
- **قفل واقعی:** مسیر پیشنهادی `SELECT "Wallets".*, "Wallets"."xmin" ... FOR UPDATE` انتخاب شد، چون نام متد همان را وعده می‌دهد. Root، رزروها و DebitRequest پس از قفل Reload می‌شوند تا مقدار کهن Track‌شده استفاده نشود. انتخاب صریح `xmin` لازم است چون `SELECT *` ستون سیستمی را نمی‌آورد. بلوک دستی `xmin` حذف و توکن به‌عنوان دفاع دوم حفظ شد.
- **بدون Fix-up:** `GetWithDebitRequestAsync` درخواست مشخص را بارگذاری یا Reload می‌کند و Approve/Reject فقط از آن استفاده می‌کنند. تست‌ها AsNoTracking، ترتیب‌های متفاوت بارگذاری و Refresh وضعیت Rejected/Cancelled را اثبات می‌کنند. تست Regression سه Command با Save میان‌مرحله اجرا می‌شود تا دقیقاً با Pipeline واقعی هم‌خوان باشد و Reload تغییر ذخیره‌نشده را برنگرداند.
- **تست همزمانی:** دو Context با Request از قبل Track‌شده و وضعیت Pending قدیمی اجرا شدند. فقط یک Approve Commit شد، Balance دقیقاً یک‌بار کم شد و یک `WalletDebitedEvent` ثبت شد. تست‌های کاربر غیرفعال نیز رد عملیات جدید، Release/Reject/Display/Refund و انقضا با Job را روی PostgreSQL اثبات کردند.
- **تست‌ها:** **۱٬۶۱۵ تست Wallet** و سپس کل Suite با **۱۱٬۷۴۷ تست موفق، صفر Failed و صفر Skipped** سبز شد.
- **مستندات:** `docs/03-modules/wallet.md` و همین گزارش به‌روز شدند.

### ✅ وضعیت اجرا — PAY-03 رفع شد: طبقه‌بندی خطاها و معنای بازبینی (۲۰۲۶-۱۲-۰۹)
- **مبنای رسمی:** طبقه‌بندی `ZarinPalExceptionFactory` با [فهرست رسمی خطاهای زرین‌پال](https://zarinpal.com/docs/paymentGateway/errorList) تطبیق داده شد. `-13` تا `-19`، `-40`، `-41` و `-55` قطعی و `-12/-52` قابل تلاش مجدد هستند. `-1` در فهرست فعلی رسمی نیست و دیگر قطعی محسوب نمی‌شود؛ بنابراین پاسخ نامعتبر یا خالی نیز در وضعیت نامشخص باقی می‌ماند، نه Failed خودکار.
- **معنای واحد بازبینی:** `IsVerificationInProgress` در کد فعلی هیچ قفل موقتی نبود و فقط Manual Review را نشان می‌داد. نام آن در دامنه، EF، Repository، Jobها و تست‌ها به `RequiresManualReview` تغییر کرد و Migration برای تغییر نام ستون اضافه شد.
- **دامنه‌ی Failedهای قبلی:** محدودیت بازیابی به پیام‌های `Reconciliation:` عمداً حفظ و در Docs صریح شد؛ رد قطعی، لغو کاربر و سایر Failedهای عادی در هر دور دوباره Verify نمی‌شوند. تست PostgreSQL این مرز را قفل می‌کند.
- **مستندات:** Payments، Payment Gateways، Background Jobs و همین گزارش به‌روز شدند. در ممیزی نهایی نیز عبارت معکوس در Inventory و فهرست Optionsهای Job اصلاح شد.
- **تست هدفمند:** ۸۴۳ تست Payment، ۶۷۳ تست Inventory/Checkout و ۱٬۶۱۵ تست Wallet با PostgreSQL واقعی، صفر Failed و صفر Skipped.
- **تأیید نهایی:** Build با `TreatWarningsAsErrors` صفر Warning/Error؛ کل Suite با **۱۱٬۷۶۷ تست موفق، صفر Failed و صفر Skipped**. Migration فقط `RENAME COLUMN` تولید می‌کند و `has-pending-model-changes` نیز صفر است.
- **کامیت مبنا:** `fix(payment): clarify gateway failures and manual review`.

### ✅ وضعیت نهایی — SEC-01 بسته شد (۲۰۲۶-۱۰-۲۰)
- **چرخش انجام‌شده:** `Jwt__Key` و `Auth__OtpPepper` با مقادیر تصادفی جدید (۴۸ بایت، Base64) در `.env` محلی جایگزین شدند؛ کلید JWT قدیمی (الگوی `Breaking\d+Bad`) دیگر در working tree و تاریخچه وجود ندارد. کلیدهای Supabase/Arvan/Kavenegar فقط از داشبورد خودشان قابل چرخش‌اند و مقادیر جدید باید در `.env`/Secret Manager جایگزین شوند (جدول وضعیت در `docs/07-operations/security-verification.md`).
- **بازنویسی تاریخچه:** `scripts/security/purge-git-history.ps1` (با fallback `python -m git_filter_repo` برای ویندوز) اجرا شد؛ ۳۴۹ commit بازنویسی شد، مسیرهای `otp.json`، `Presentation/appsettings.Production.json`، `MainApi/.env`، `MainApi/appsettings.json` و `DataAccessLayer/MechanicContext.cs` از تاریخچه حذف شدند و مقادیر راز با `CHANGE_ME` جایگزین شد. بکاپ پیش از بازنویسی در `%USERPROFILE%\mechanic-pre-rewrite-*.bundle` نگه داشته شد (حاوی رازهای قبل از چرخش است؛ پس از تکمیل چرخش کلیدهای بیرونی حذف شود).
- **تأیید:** `gitleaks git` **۰ یافته** (از ۱۵۰)؛ الگوی کلید لو‌رفته در تاریخچه **۰ مورد**؛ `verify-security.ps1 -FailOnHistoricalSecrets` **PASS**؛ build با `-warnaserror` و ۱۱٬۵۹۹ تست بدون رگرسیون؛ `gitleaks dir` صفر؛ هیچ بستهٔ آسیب‌پذیر.
- **پس از بازنویسی:** دو fixture تست و دو سند `skills/` که redaction به‌اشتباه دستکاری کرده بود بازبینی و اصلاح شدند (کلید تست JWT اکنون در runtime ساخته می‌شود تا الگوی لو‌رفته در مخزن ذخیره نشود)؛ `purge-git-history.ps1` نیز به‌جای regex-escaping از replacement لفظی استفاده می‌کند و مسیر `DataAccessLayer/MechanicContext.cs` را حذف می‌کند تا اجرای مجدد تکرارپذیر باشد.
- **force-push انجام شد:** تاریخچهٔ بازنویسی‌شده با `git push --force-with-lease` روی `origin/main` منتشر شد؛ remote اکنون همان تاریخچهٔ پاک را دارد. تنها اقدام بیرونی باقی‌مانده، چرخش کلیدهای سه سرویس بیرونی در داشبوردهایشان و به‌روزرسانی `.env`/Secret Manager است. job هفتگی `secret-history-scan` در CI از این پس سبز است.
- **hook محلی:** با `scripts/security/install-git-hooks.ps1` فعال شد (`core.hooksPath=.githooks`).

---

## فهرس اولویت‌ها

| فاز | موضوع | تعداد یافته | شدت |
|---|---|---|---|
| ۰ | رازهای افشاشده در مخزن (فوری — قبل از هر تغییر دیگری) | ۲ | بحرانی |
| ۱ | کنترل دسترسی معیوب (Broken Access Control) | ۴ | بحرانی/مهم |
| ۲ | امنیت پرداخت، توکن و نشست | ۵ | مهم |
| ۳ | سخت‌سازی وب و آپلود فایل | ۶ | متوسط |
| ۴ | نظافت پیکربندی و زیرساخت | ۵ | کم |
| ۵ | نقشه راه اجرایی و تأیید نهایی | — | — |
| ۶ | نقاط قوت امنیتی موجود (حفظ شود) | — | — |

---

## فاز ۰ — رازهای افشاشده در مخزن (اولویت مطلق، فوری)

### SEC-01 [بحرانی] اعتبارنامه‌هایproduction در فایل‌های ردیابی‌شده Git
**محل‌ها:**
- `Presentation/appsettings.json:4,9` — کلید Access/Secret آرشیو S3 (ArvanCloud)
- `Presentation/appsettings.json:119` — کلید امضای JWT به‌صورت متن ساده (۴۳ کاراکتر با الگوی `Breaking…Bad!…`؛ مقدار عمداً در این گزارش نقل نشده — پس از فاز ۰ در `.env` نگهداری می‌شود)
- `Presentation/appsettings.json:123` — کلید API پیامک Kavenegar
- `Presentation/appsettings.json:222,230` — تکرار کلیدهای S3 در بخش `Storage`
- **`otp.json` (رأس مخزن، ۳ مگابایت):** لاگ یک نشستِ عامل هوشمند که نسخه کامل `appsettings.Production.json` را در خود دارد؛ شامل **اعتبارنامه زندهٔ دیتابیس production روی Supabase** (`postgres.cjcahidscpiatcgctfnx` روی `aws-1-ap-northeast-1.pooler.supabase.com`، خطوط ~۱۱۱۶۵–۱۲۱۷۱)، کلید JWT و کلید Kavenegar.
- `appsettings.Production.json` در تاریخچهٔ Git موجود است (از working tree حذف شده اما در تاریخچه مانده).

**سناریوی حمله:** هر کسی با دسترسی به مخزن (یا تاریخچهٔ آن) می‌تواند توکن JWT جعلی با نقش Admin بسازد (`alg=HS256` همان کلید)، به دیتابیس production وصل شود و داده‌ها را بخواند/بنویسد، از S3 فایل حذف کند یا پیامک دلخواه بفرستد.

**راه‌حل تمیز (ترتیب اجرا):**
1. **چرخش (rotate) همهٔ اعتبارنامه‌ها — فرض کنید لو رفته‌اند:**
   - رمز دیتابیس Supabase (پنل Supabase → Database → Reset password)
   - مالکیت/merchant جدید برای S3 ArvanCloud
   - کلید API جدید Kavenegar
   - تولید کلید JWT جدید با `RandomNumberGenerator` (حداقل ۴۳ بایت → base64) و **ذخیره در متغیر محیطی/Secret Manager** — نه در کد.
2. **پاک‌سازی تاریخچهٔ Git:** فایل‌های `otp.json` و `appsettings.Production.json` (نسخهٔ حاوی رازها) را با `git filter-repo --invert-paths --path otp.json --path Presentation/appsettings.Production.json` از تاریخچه حذف کنید و force-push کنید (هماهنگ با تیم). پس از پاک‌سازی، رازهای قبلی بی‌اعتبار خواهند شد زیرا چرخش خورده‌اند.
3. **جابه‌جایی رازها به محیط:** در کد، تمام مقادیر حساس از `IOptions<T>` با اعتبارسنجی هنگام استارت خوانده شوند (الگوی موجود `ValidateRequiredConfiguration` را گسترش دهید) و در appsettings فقط **placeholder** بماند:
   ```json
   "Jwt": { "Key": "" }   // مقدار واقعی از env: Jwt__Key
   ```
4. **جلوگیری از تکرار:** فایل `.gitleaks.toml` موجود است اما `otp.json`/appsettings را پوشش نمی‌دهد. آن را طوری تنظیم کنید که در pre-commit hook و CI اجرا شود و در صورت کشف راز، بیلد fail شود:
   ```bash
   gitleaks protect --staged   # pre-commit
   gitleaks detect --no-git    # CI
   ```

**تأیید:** `git log --all -p | grep -c "Breaking"` باید صفر باشد؛ `dotnet run` فقط با env varها بالا بیاید.

---

## فاز ۱ — کنترل دسترسی معیوب (Broken Access Control)

### SEC-02 [بحرانی] کاربران عادی می‌توانند برداشت دیگران را علامت بزنند/رد کنند
**محل:** `Presentation/Wallet/Endpoints/WalletController.cs:177-187` (`POST /{id}/reject`) و `:189-202` (`POST /{id}/mark-paid`) — کنترلر فقط `[Authorize]` کلاسی دارد (بدون نقش).
هندلرها هیچ بررسی نقش/مالکیت نمی‌کنند: `MarkWithdrawalPaidHandler.cs:25` فقط فراخوان را به‌عنوان `adminId` ثبت می‌کند و در خط ۵۳ کیف پول کاربرِ دیگری را دبیت می‌کند؛ `RejectWithdrawalHandler.cs:23-35` رزرو را آزاد می‌کند.

**سناریو:** کاربر با توکن خودش `POST /api/v1/wallet/{withdrawalId}/mark-paid` را صدا می‌زند → برداشتِ کاربر دیگری «پرداخت‌شده» علامت می‌خورد (کیف پول قربانی دبیت می‌شود در حالی که پولی به او نرسیده) یا رد می‌شود (موجودی رزروشده آزاد می‌شود). مسیر درست و محافظت‌شده در `AdminWalletWithdrawalController.cs:74-89` با `[Authorize(Roles = "Admin")]` وجود دارد.

**راه‌حل تمیز (دفاع لایه‌ای، هم.repository):**
1. در کنترلر، همان الگوی مسیر ادمین را تکرار کنید:
   ```csharp
   [HttpPost("{id:guid}/reject")]
   [Authorize(Roles = "Admin")]      // افزودن
   [HttpPost("{id:guid}/mark-paid")]
   [Authorize(Roles = "Admin")]      // افزودن
   ```
2. دفاع در عمق در هندلر (الگوی موجود پروژه از `CancelOrderHandler.cs:22` را کپی کنید — بررسی `currentUserService.IsAdmin`):
   ```csharp
   if (!currentUserService.IsAdmin)
       return ServiceResult<Unit>.Failure("دسترسی مجاز نیست.");
   ```
3. تست‌های موجود برای مسیر ادمین (`AdminWalletWithdrawalController`) را حفظ کنید؛ تست جدید «کاربر غیرادمین 403 می‌گیرد» اضافه کنید (بدون تضعیف تست‌های موجود).

### SEC-03 [مهم] IDOR روی پروفایل کاربر: خواندن/تغییر هر کاربر با شناسه
**محل:** `Presentation/User/Endpoints/UserController.cs:13-32` — `GET/PUT /api/v1/users/{id}` با `[Authorize]` کلاسی اما بدون بررسی مالکیت؛ `GetUserByIdHandler`/`UpdateUserHandler` هیچ `ICurrentUserService` ندارند و `UserProfileDto` شامل تلفن/ایمیل/آدرس است.

**راه‌حل تمیز (هم‌راستا با الگوی موجود `GetPaymentsByOrderHandler.cs:27`):**
```csharp
// GetUserByIdHandler / UpdateUserHandler
var currentUserId = currentUserService.UserId!.Value;
if (request.UserId != currentUserId && !currentUserService.IsAdmin)
    return ServiceResult<...>.Failure("دسترسی مجاز نیست."); // یا Forbid
```
اگر کاربر «پروفایل خودم» را می‌خواهد، مسیر `/api/v1/users/me` (خواندن/ویرایش از claims) اضافه شود؛ مسیر `{id}` برای ادمین‌ها با بررسی نقش محدود بماند.
**تأیید:** تست یکپارچه/واحدی: توکن کاربر A روی شناسهٔ کاربر B → 403.

### SEC-04 [مهم] اندپوینت افشای اطلاعات تخفیف بدون احراز هویت
**محل:** `Presentation/Discount/Endpoints/AdminDiscountsController.cs:55-56` — `[AllowAnonymous] GetDiscountInfo` داخل کنترلر `Roles="Admin"`.

**تحلیل:** اگر این مسیر برای «بررسی کد تخفیف در سبد خرید» لازم است، باید **کنترلر عمومی مجزایی** با DTO حداقلی (بدون آمار مصرف/سقف) بگیرد، نه `[AllowAnonymous]` زیر مسیر `/admin/`.
**راه‌حل تمیز:** یا (الف) حذف `[AllowAnonymous]` و فقط ادمین‌ها، یا (ب) انتقال به `DiscountsController` عمومی با پاسخ حداقلی.

### SEC-05 [مهم] لیست سفید IP ادمین عملاً غیرفعال است
**محل:** `Presentation/Common/Middleware/SecurityMiddleware.cs:16` — پیشوند `/api/admin` بررسی می‌شود، اما همهٔ مسیرهای ادمین `api/v{version}/admin/...` هستند → هیچ‌گاه مطابقت نمی‌کند. همچنین `:34-35` وقتی لیست خالی باشد **fail-open** (اجازه به همه) است.

**راه‌حل تمیز:**
```csharp
private static bool IsAdminPath(PathString path) =>
    path.StartsWithSegments("/api") &&
    path.Value!.Contains("/admin/", StringComparison.OrdinalIgnoreCase);
```
و fail-closed: اگر تنظیمات ادمین وجود دارد ولی لیست خالی است → رد (۴۰۳) + هشدار در لاگ. لیست از `Security:AdminIpWhitelist` در production باید آی‌پی‌های واقعی اتاق عملیات را داشته باشد.
**تأیید:** از آی‌پی خارج از لیست، `GET /api/v1/admin/users` → 403.

---
## فاز ۲ — امنیت پرداخت، توکن و نشست (مهم)

### SEC-06 [مهم] وب‌هوک پرداخت بدون هیچ احراز هویت (پیش‌فرض خاموش)
**محل‌ها:** `Presentation/Payment/Endpoints/PaymentsController.cs:65` — `POST /api/v{version}/payments/webhooks/{gateway}` هیچ `[Authorize]`/امضا/IP ندارد؛ `appsettings.json:94-95` هر دو فلگ `Payment.Callback.SignatureRequired=false` و `Payment.Callback.IpWhitelistRequired=false` هستند؛ `WebhookIpWhitelistMiddleware.cs:41-49` وقتی فلگ خاموش است **fail-open** لاگ می‌زند و رد می‌کند؛ nonce validation هم در `PaymentService.cs:189-209` پشت فلگ است؛ `Zarinpal:AllowedIps: []` خالی است.

**تحلیل تأثیر:** وب‌هوک جعلی می‌تواند وضعیت تراکنش‌ها را دستکاری کند (حذف/تأخیر تأیید سفارش = DoS تجاری). خودِ واریز به کیف پول نیازمند verify واقعی از درگاه است (`PaymentService.cs:145` مبلغ با رکورد سمت سرور تطبیق داده می‌شود — این قسمت سالم است)، بنابراین «شارژ جعلی» ممکن نیست، اما خرابکاری در وضعیت سفارش/تراکنش ممکن است.

**راه‌حل تمیز:**
1. در production هر دو فلگ را `true` کنید (`appsettings.Production.json`).
2. `Zarinpal:AllowedIps` را با آی‌پی‌های رسمی زرین‌پال پر کنید.
3. fail-closed: اگر فلگ روشن است ولی لیست خالی → رد با ۵۰۳ + هشدار (نه عبور بی‌قید).
4. اعتبارسنجی امضا: nonce را همیشه اجباری کنید (حذف قید فلگ‌بودن در مسیر production یا پیش‌فرض true).
5. `{gateway}` route param نادیده گرفته می‌شود — یا به allowlist تبدیل شود یا از مسیر حذف شود.

### SEC-07 [مهم] ری‌فرش‌توکن به‌صورت متن ساده ذخیره و مقایسه می‌شود
**محل‌ها:** `Infrastructure/Auth/Configurations/SessionConfiguration.cs:21-25` (ذخیره متن ساده)، `Infrastructure/Auth/Repositories/SessionRepository.cs:16` (`s.RefreshToken == refreshToken`).

**راه‌حل تمیز:** هنگام ساخت نشست، هش SHA-256 توکن را ذخیره کنید و جست‌وجو را با ورودی هش‌شده انجام دهید:
```csharp
// ساخت: token = RefreshToken.Generate(); storeHash = SHA256(token.Value)
// جست‌وجو: var hash = SHA256(requestToken); s.RefreshTokenHash == hash
```
نقاط قوت موجود را حفظ کنید: چرخش توکن (`SessionService.cs:73-90`)، کوکی `__Host-refresh` با HttpOnly/Secure/SameSite=Strict، ابطال در logout و تغییر رمز (`UserPasswordChangedEventHandler.cs:32-35`).

### SEC-08 [مهم] کد OTP با SHA-256 ساده (بدون نمک) ذخیره می‌شود
**محل:** `Infrastructure/Auth/Services/OtpService.cs:21`.

**تحلیل:** کد ۶ رقمی فقط ۱۰⁶ حالت دارد؛ با افشای دیتابیس، حملهٔ آفلاین در چند ثانیه موفق می‌شود. سدهای آنلاین موجود هستند (سقف ۵ تلاش، محدودیت ارسال، CSPRNG).

**راه‌حل تمیز:** هش با کلید سرور (pepper) یا BCrypt با work factor پایین:
```csharp
using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_pepper)); // pepper از env
var hash = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(code)));
```
(کل Pepper از SEC-01 چرخش/محیط‌گیری پیروی کند.)

### SEC-09 [مهم] قفل حساب پس از تلاش‌های ناموفق پیاده‌سازی نشده
**محل‌ها:** `Application/Auth/Features/Shared/AuthOptions.cs:13-14` تنظیمات `MaxFailedLoginAttempts=5`/`LockoutDurationMinutes=15` تعریف شده اما **هرگز به کانفیگ bind و هرگز خوانده نمی‌شود**؛ `VerifyOtpHandler.cs` و `GoogleLoginHandler.cs` هیچ `user.IsLockedOut` بررسی نمی‌کنند. منطق دامنه در `Domain/User/Aggregates/User.cs:220-229` وجود دارد ولی فراخوانی نمی‌شود.

**راه‌حل تمیز:**
```csharp
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection("Auth"));
// در VerifyOtpHandler (قبل از تولید/بررسی کد):
var lockResult = user.RegisterFailedAttempt(now, options.MaxFailedLoginAttempts, options.LockoutDurationMinutes);
if (lockResult.IsFailure) return lockResult.Error;
```
(نام متد دامنه را از `User.cs:220-229` بخوانید و استفاده کنید.)

### SEC-10 [مهم] پنجرهٔ ابطال توکن دسترسی تا ۶۰ دقیقه
**توضیح:** `AuthenticationExtensions.cs:54-65` در `OnTokenValidated` فقط الگوریتم را بررسی می‌کند؛ توکن‌های نشست‌های ابطال‌شده (logout همه، تغییر رمز، ابطال ادمین) تا انقضا معتبر می‌مانند. `SessionActivityMiddleware.cs:19,49` فقط فعالیت را ثبت می‌کند و درخواست را رد نمی‌کند.

**راه‌حل تمیز (دو گزینه، ترکیبی بهترین):**
- کوتاه‌مدت: کاهش عمر access token به ۱۵ دقیقه (refresh چرخش دارد).
- بلندمدت: بررسی ابطال در `OnTokenValidated` از طریق claim `sid` با کش کوتاه (مثلاً ۳۰ ثانیه) روی `SessionRepository`:
```csharp
if (context.Principal!.FindFirst("sid")?.Value is { } sid &&
    !await sessionStore.IsActiveCachedAsync(sid, ct)) context.Fail("Session revoked");
```

---

## فاز ۳ — سخت‌سازی وب و آپلود فایل (متوسط)

### SEC-11 [متوسط] Open Redirect در کالبک شارژ کیف پول
**محل:** `Presentation/Wallet/Endpoints/WalletController.cs:286-296` — `ResolveFrontendBaseUrl()` هدر `Origin` خام را بدون allow-list می‌پذیرد و در خط ۱۱۴ کاربر را به `frontendBase + callbackPath` ریدایرکت می‌کند (کنترلر `topup/callback` در خط ۷۲ `[AllowAnonymous]` است).

**راه‌حل تمیز (هم‌راستا با الگوی موجود `CurrentUserService.cs:59-76` که Origin را در برابر allow-list بررسی می‌کند):**
```csharp
var origin = Request.Headers["Origin"].ToString();
if (_allowedOrigins.Contains(origin)) return origin;      // از Security:AllowedOrigins
return _frontendOptions.BaseUrl;                          // پیش‌فرض امن
```

### SEC-12 [متوسط] CORS با `AllowAnyHeader`/`AllowAnyMethod` همراه اعتبارنامه
**محل:** `Presentation/Common/Extensions/CorsExtensions.cs:24-25`.
**راه‌حل تمیز:** مethods و هدرهای موردنیاز را صریح کنید: `.WithMethods("GET","POST","PUT","DELETE").WithHeaders("Content-Type","Authorization","X-Requested-With")` (اصل least privilege). Origins از کانفیگ — این بخش درست است.

### SEC-13 [متوسط] نام فایل آپلود از کلاینت گرفته می‌شود
**محل‌ها:** `Infrastructure/Storage/Services/S3FileStorageService.cs:28-29` (قطعهٔ آخر کلید = نام خام کلاینت؛ `CreateBrandHandler.cs:55-57` پسوند از `Path.GetExtension(clientFileName)`؛ `UpdateBrandHandler.cs:40-42` مشابه).
**تحلیل:** `FilePath.CreateForUpload` از traversal (`..`، `:`) جلوگیری می‌کند (خوب است)، ولی پسوند دوسرخته (`x.php.jpg`) و انکدینگ/URL عمومی باقی می‌ماند.
**راه‌حل تمیز:**
```csharp
var ext = Path.GetExtension(fileName).ToLowerInvariant();
// فقط پسوندهای مجاز تصویب‌شدهٔ content-type معتبر:
if (!AllowedExtensions.Contains(ext)) ext = ".bin";
var key = $"{folder}/{Guid.NewGuid()}{ext}";   // نام کاملاً سمت سرور
```
برای Brand همان الگو: پسوند از content-type اعتبارسنجی‌شدهٔ magic-byte مشتق شود (`ImageSniffer` موجود)، نه از `Path.GetExtension`.

### SEC-14 [متوسط] هندلرهای کیف پول به `userId` درخواست اعتماد می‌کنند
**محل‌ها:** `GetWalletLedgerHandler.cs:15-17` (`request.UserId` جای کاربر جاری)، `ExportWalletLedgerHandler.cs:17` (بدون `ICurrentUserService`)، همچنین `GetWalletTransfersHandler.cs:14`، `GetFraudAlertsHandler.cs:16`، `GetPendingDebitRequestsByUserHandler.cs:18`، `GetWalletBalanceHandler.cs:19` (fallback به request).
**تحلیل:** امروز فقط از کنترلرهای `[Authorize(Roles="Admin")]` قابل دسترسی است، اما شکننده است (یک اشتباه در کنترلر = افشای کلی).
**راه‌حل تمیز:** در همهٔ این هندلرها `request.UserId` حذف و از `currentUserService` استفاده شود؛ برای ادمین، پارامتر اختیاری با نقش‌آگاهی (اگر `IsAdmin`).

### SEC-15 [متوسط] Rate limit وقتی آی‌پی خالی است کاملاً رد می‌شود
**محل:** `RateLimitMiddleware.cs:22-26` — وقتی `RemoteIpAddress` تهی است، فیلتر رد می‌شود (بدون محدودیت). کلیدها global (نه به‌ازای endpoint).
**راه‌حل تمیز:** آی‌پی ناشناس = باکت مجزای محدودشده (`"unknown"` با حد پایین)؛ افزودن policy به‌ازای endpoint برای `/auth/otp`.

### SEC-16 [متوسط] اندپوینت «تعداد خوانده‌نشده» بدون احراز هویت
**محل:** `Presentation/Notification/Endpoints/NotificationsController.cs:34` — `[AllowAnonymous]` روی `unread-count` در حالی که بقیهٔ کنترلر `[Authorize]` است.
**راه‌حل تمیز:** حذف `[AllowAnonymous]` (بازمهندسی برای «تعداد ۰» از مهمان اگر لازم است — یا با سرویس بدون افشای داده).

---
## فاز ۴ — نظافت پیکربندی و زیرساخت (کم)

### SEC-17 [کم] `appsettings.Development.json` هم شامل راز است
`Presentation/appsettings.Development.json:9-12` رمز دیتابیس محلی و `:31` همان کلید JWT هاردکد شده. توسعه‌دهنده‌ها باید `dotnet user-secrets` استفاده کنند. **راه‌حل:** حذف مقادیر از فایل ردیابی‌شده + آموزش تیم؛ در dev کلید جداگانه با fallback generate.

### SEC-18 [کم] `docker-compose.yml` چند اشکال امنیتی/عملیاتی
`docker-compose.yml`: `TrustServerCertificate=True;Encrypt=False` در connection string خط ۵۱ (TLS/Egress دیتابیس خاموش)؛ `ASPNETCORE_ENVIRONMENT=Development` برای سرویس api خط ۵۰ (صفحه‌های خطای پرجزئیات و رفتار dev در محیط کانتینری)؛ `dockerfile: MainApi/Dockerfile` خط ۴۱ مسیر شکسته (Dockerfile واقعی `Presentation/Dockerfile`)؛ رمزار عبور روی خط فرمان `sqlcmd` خط ۲۹/۱۶ در process list دیده می‌شود.
**راه‌حل تمیز:** حذف `TrustServerCertificate` (استفاده از cert معتبر یا DDNS داخلی)، `ASPNETCORE_ENVIRONMENT=Production` + override از `.env`، اصلاح مسیر Dockerfile، استفاده از فایل secret/`MSSQL_SA_PASSWORD` فقط env.

### SEC-19 [کم] اعتبارسنجی TLS در رشته‌های اتصال production خاموش است
در نسخهٔ تاریخی `appsettings.Production.json` (داخل `otp.json`): `Trust Server Certificate=true` در هر ۴ رشتهٔ اتصال Supabase. حتی با TLS، اعتبارسنجی گواهی غیرفعال است (حمله MITM در شبکه). **راه‌حل:** حذف این گزینه (Supabase گواهی معتبر دارد) — همراه چرخش SEC-01.

### SEC-20 [کم] `AllowedHosts: "*"`
`appsettings.json:12` — Host header injection (mangling لینک‌ها/کش). **راه‌حل:** لیست دامنه‌های واقعی (`ledka-co.ir`, دامنهٔ API).

### SEC-21 [کم] عمر OTP هاردکد ۲ دقیقه虽然有 config تنظیم‌شده
`SendOtpHandler.cs:42` از `TimeSpan.FromMinutes(2)` استفاده می‌کند در حالی که `Auth:OtpExpirationMinutes` (پیش‌فرض ۵) نادیده گرفته می‌شود. **راه‌حل:** خواندن از IOptions — رفتار امنیتی منسجم با پیکربندی.

### SEC-22 [کم/اطلاعاتی] کدهای مرده با اعتماد به `IsAdmin` از درخواست
`Presentation/Support/Requests/SupportRequests.cs:12` (`CloseTicketRequest(bool IsAdmin)`) و `Application/Support/Features/Queries/GetTicket/GetTicketHandler.cs:20` (اعتماد به `RequestingUserId, IsAdmin` خودِ درخواست) — امروز استفاده نمی‌شوند. **راه‌حل:** حذف یا سیم‌کشی از claims (اگر قرار است استفاده شوند، پرچام `IsAdmin` هرگز نباید از ورودی کلاینت بیاید).

### SEC-23 [اطلاعاتی] `MockGatewayController` ورودی را escape‌نشده در HTML بازتاب می‌دهد
`Presentation/Payment/Endpoints/MockGatewayController.cs:22,24` — فقط در Development باز می‌شود (`:15-16`)، ولی برای شبیه‌سازی جعلی در staging خطرناک است. **راه‌حل:** تضمین `EnableMockGateway=false` در staging/production + HtmlEncode یا استفاده از view.

### SEC-24 [اطلاعاتی] ساخت خودکار کاربر برای هر شماره تلفن
`SendOtpHandler.cs:24-33` برای شمارهٔ ناشناس کاربر می‌سازد (طرح «اول OTP»). پاسخ یکسان است (خوب)، ولی ثبت‌نام معمولی وجود ندارد → هر دارندهٔ شمارهٔ معتبر حساب می‌سازد. این جنبهٔ طراحی محصول است، نه باگ؛ فقط اگر ثبت‌نام با تأیید دامنهٔ دیگری همر CONTEXT، مستند شود.

### SEC-25 [اطلاعاتی] ارتقای ادمین از طریق کانفیگ
`appsettings.json:110-114` — `InitialAdmin:PhoneNumbers` هنگام ورود نقش Admin می‌دهد. **توصیه:** این لیست فقط برای bootstrap اولیه باشد و در production خالی/از env با حساب مخصوص خوانده شود؛ تغییر در مخزن نمایان باشد.

---

## فاز ۵ — نقشه راه اجرایی و تأیید

**ترتیب اجرا (هر فاز مستقل قابل عرضح):**

1. **فوری (بدون تغییر کد، اول هر کار دیگر):** چرخش اعتبارنامه‌ها (SEC-01). تأمین env/secret manager. بدون این گام، هر اصلاح کد بی‌فایده است.
2. **فوری (پس از چرخش):** پاک‌سازی تاریخچهٔ Git (SEC-01#2) + gitleaks در pre-commit و fail در CI.
3. **روز ۱–۲ کد (بحرانی):** SEC-02، SEC-03، SEC-05 — تغییرات کوچک و متمرکز روی همان الگوهای موجود پروژه (`[Authorize(Roles)]` + بررسی `ICurrentUserService.IsAdmin` در هندلر). تست‌های واحد/یکپارچهٔ جدید برای «۴۰۳».
4. **هفتهٔ ۱:** SEC-06,07,08,09 (پرداخت + توکن/نشست).
5. **هفتهٔ ۲:** SEC-10..16 (نشست/ردیابی ابطال، وب، آپلود، rate limit).
6. **هفتهٔ ۳:** فاز ۴ (پیکربندی، docker، نظافت) + کدهای مرده.
7. **مستمر:** فاز ۶ + بازبینی امنیتی دوره‌ای.

**چک‌لیست تأیید نهایی:**
- `dotnet build -warnaserror` + اجرای کامل تست‌ها (بدون رگرسیون — تست‌های فعلی حفظ شوند).
- تست‌های امنیتی جدید: ۴۰۳ برای SEC-02/03/05؛ هش توکن (SEC-07)؛ fail-closed وبهوک (SEC-06).
- اسکن: `dotnet list package --vulnerable`؛ `gitleaks detect`؛ `npm audit` (اگر اگر前端 جدا است)؛ docker `trivy image` (در محیط دارای Docker).
- بررسی دستی: نیازمند تغییرات کانفیگ production (کلیدهای rotated، فلگ‌ها روشن، allow-listها پر) پیش از استقرار.

**وضعیت اجرای چک‌لیست (فاز ۵):** همهٔ موارد بالا خودکار شده‌اند: `scripts/security/verify-security.ps1` (اجرای محلی)
و `.github/workflows/ci.yml` (چهار job: اسکن اسرار بازهٔ commit، اسکن کل تاریخچه، build+test، dependency audit).
تنها اقلام باقی‌مانده، اقدامات دستی SEC-01 هستند: **چرخش اعتبارنامه‌ها**، **بازنویسی تاریخچهٔ Git**
(`scripts/security/purge-git-history.ps1`) و سپس تأیید با `verify-security.ps1 -FailOnHistoricalSecrets`.
رویهٔ کامل و چک‌لیست انتشار در [`docs/07-operations/security-verification.md`](docs/07-operations/security-verification.md) است.

---

## فاز ۶ — نقاط قوت امنیتی موجود (حفظ شود)

این موارد در پروژه دستکاری نمی‌شوند و از فاز ۶ به بعد با تست و اسکن خودکار نگهبانی می‌شوند (`Tests/Security/` — سند: `docs/07-operations/security-invariants.md`):
1. **هش رمز با BCrypt.Net work factor 12** (`Infrastructure/Security/Services/PasswordHasher.cs:12`).
2. **تولید OTP با CSPRNG** (`Domain/Security/ValueObjects/OtpCode.cs:31`) و ذخیرهٔ هش‌شده.
3. **کوکی ری‌فرش امن** (`__Host-refresh`، HttpOnly/Secure/SameSite=Strict — `AuthCookieService.cs:37-56`) + چرخش توکن + `[ValidateAntiForgeryToken]` روی refresh (`AuthController.cs:90`).
4. **هدرهای امنیتی کامل** — HSTS/CSP (با nonce)/X-Frame/Referrer/Permissions + COOP/COEP/CORP (`SecurityHeadersMiddleware.cs`).
5. **پارامتری‌سازی کامل SQL** — تمام Dapper/EF از پارامتر استفاده می‌کنند؛ هیچ تزریق SQL یا فرمان یا XXE یافت نشد.
6. **تأیید مبلغ پیش از اعمال پرداخت** (`PaymentService.cs:145`, `CompleteWalletTopUpHandler.cs:66-85`).
7. **JWT validation سختگیرانه** (issuer/audience/lifetime/alg pinned HS256/ClockSkew 30s — `AuthenticationExtensions.cs:33-65`).
8. **رمزنگاری کش Redis با AES-GCM** (`EncryptedRedisCacheService.cs:126,149`).
9. **بدون BinaryFormatter/MD5/SHA1/DES/new Random** در کد production؛ لاگ بدون بدنهٔ درخواست/هدر Authorization.
10. **RateLimitMiddleware با IP اتصال** (نه X-Forwarded-For قابل جعل — تا وقتی پروکسی مطمئن تنظیم نشده).

---

*پایان گزارش — فازهای ۰ تا ۶ پیاده‌سازی شدند، تاریخچهٔ Git در ۲۰۲۶-۱۰-۲۰ بازنویسی شد و `gitleaks` روی تاریخچه صفر یافته دارد. اقدامات بیرونی باقی‌مانده: چرخش کلیدهای Supabase/Arvan/Kavenegar در داشبوردها + به‌روزرسانی `.env`/Secret Manager، و درخواست purge از GitHub Support برای `refs/pull/*` که ممکن است همچنان به commitهای قدیمی اشاره کند (رویه: `docs/07-operations/security-verification.md`).*

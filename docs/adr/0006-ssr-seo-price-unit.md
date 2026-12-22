# ADR-0006: رندر سمت سرور، سئو و واحد قیمت

- وضعیت: پذیرفته‌شده
- تاریخ: 2026-12-22

## تصمیم

- **میزبانی SSR**: `@angular/ssr` و `@angular/platform-server` هم‌نسخه با `@angular/core` (22.3.2)
  نصب شده‌اند. آداپتور Cloudflare برای این نسخه نصب نشده است؛ بنابراین سرور SSR به‌صورت سرویس Node
  جدا (`dist/ledka/server/server.mjs` با Express) اجرا می‌شود و مسیرهای عمومی به آن هدایت می‌شوند.
  `security.allowedHosts` فقط `localhost`، `127.0.0.1`، `ledka.ir` و `www.ledka.ir` را می‌پذیرد.
- **حالت رندر**: صفحه اصلی، فهرست محصولات، جزئیات محصول، فهرست دسته‌بندی و جزئیات دسته‌بندی با
  `RenderMode.Server`؛ بقیه مسیرها از جمله auth، cart، checkout، dashboard/profile، order، payment
  و admin با `RenderMode.Client`. `app.config.server.ts` در سرور `HttpBackend` را به `FetchBackend`
  نگاشت می‌کند تا درخواست‌های HTTP روی Node انجام شوند و hydration با `provideClientHydration()`
  داده تکراری نگیرد. کلاینت تولیدشده NSwag از `FileReader` برای خواندن Blob استفاده می‌کند؛ به‌جای
  ویرایش فایل تولیدشده، یک shim سبک `FileReader` فقط در `src/server.ts` ثبت شده است.
- **واحد قیمت**: قیمت‌های کاتالوگ در بک‌اند به تومان (`IRT`) ذخیره می‌شوند. `priceCurrency` در
  JSON-LD مقدار `IRT` و `price` همان مبلغ خام تومان است؛ تبدیل به ریال انجام نمی‌شود تا عدد نمایش‌داده‌شده
  با داده ساختاریافته یکی باشد. (توجه: `IRT` کد رسمی ISO 4217 نیست و در Rich Results Test ممکن است
  هشدار واحد پول نمایش داده شود.)
- **سئو**: `SeoService` در `core/seo` عنوان، توضیحات متا، canonical و OpenGraph را تنظیم می‌کند و
  فقط از facade ها (`ProductDetailFacade`، `ProductListFacade`، `CategoryDetailFacade`، `CategoryFacade`)
  فراخوانی می‌شود. JSON-LD با mapper خالص `product-seo.mapper.ts` ساخته می‌شود و شامل `Product`،
  `Offer` و `BreadcrumbList` است؛ `aggregateRating` فقط وقتی `reviewCount > 0` باشد اضافه می‌شود.
  JSON-LD موجود صفحه اصلی (`WebSite`) حفظ شده و صفحه محصول اسکریپت جداگانه با `data-seo-id="product"`
  دارد؛ تکرار `WebSite` ساخته نشده است.
- **sitemap و robots**: `GET /sitemap.xml` در سرور Node از endpoint عمومی و صفحه‌بندی‌شده
  `GET /api/v1/products/slugs` (شامل `id`، `slug` و `updatedAt`) استفاده می‌کند، نشانی محصول‌ها را
  به شکل `/products/{id}` می‌سازد (مسیر جزئیات محصول در فرانت‌اند با شناسه GUID کار می‌کند) و نتیجه را
  یک ساعت در حافظه کش می‌کند. `public/robots.txt` مسیرهای خصوصی را منع و sitemap را معرفی می‌کند.
- **بک‌اند**: `PublicProductDetailDto` میانگین امتیاز و تعداد نظر را برمی‌گرداند و
  `GetProductSlugsQuery` صفحه‌بندی‌شده slug محصولات فعال و حذف‌نشده را ارائه می‌دهد.

## گزینه‌های ردشده

- استفاده از آداپتور Cloudflare برای SSR: بسته سازگار با نسخه 22.3.2 در دسترس نبود.
- تبدیل مبلغ تومان به ریال در JSON-LD: با قیمت نمایش‌داده‌شده در صفحه ناهم‌خوان می‌شد.
- ساخت sitemap در کلاینت: برای خزنده‌ها HTML اولیه لازم است و کش سمت سرور ساده‌تر است.

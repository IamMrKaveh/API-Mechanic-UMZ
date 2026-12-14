# تست‌های بک‌اند — راهنما و جدول انتقال وضعیت سفارش

## اجرای سوئیت

پیش‌شرط: سرویس Podman API روی `tcp://localhost:2375` زنده باشد (Preflight با probe گذرواژهٔ تصادفی) و متغیرها ست باشند:

```bash
export MECHANIC_CONTAINER_ENGINE=podman
export MECHANIC_REQUIRE_CONTAINERS=true
export DOCKER_HOST=tcp://localhost:2375
dotnet build --no-restore
dotnet test --no-build -s Podman.runsettings --logger "trx;LogFileName=backend.trx" --results-directory artifacts/test-results
```

با `MECHANIC_REQUIRE_CONTAINERS=true` نبودن موتور کانتینر یعنی Fail (نه Skip). همهٔ تست‌ها روی Postgres کانتینری محلی اجرا می‌شوند؛ `LocalPostgresConnectionGuard` هر اتصال غیرلوکال را رد می‌کند.

ساختار: `Tests/Domain` (واحد دامنه)، `Tests/Application` (handler/validator)، `Tests/Infrastructure` و `Tests/Integration` (Postgres واقعی)، `Tests/Presentation` (کنترلر)، `Tests/EndToEnd` (فلوهای HTTP روی `MechanicWebApplicationFactory` در محیط Testing)، `Tests/Architecture` و `Tests/Security`.

## جدول انتقال وضعیت سفارش

منبع حقیقت دامنه: `Domain/Order/ValueObjects/OrderStatusValue.cs` (دیکشنری `Transitions`).
منبع انتقال‌های ادمین در UI: `Application/Order/Mapping/OrderStatusTransitionResolver.cs` — فقط انتقال‌های مستقیمِ قابل انجام با `UpdateOrderStatusHandler` را فهرست می‌کند؛ انتقال‌هایی مثل لغو/انقضا/پرداخت که مسیر اختصاصی دارند در آن نیستند.

| از | مجاز در دامنه | مجاز برای ادمین (Resolver) |
| --- | --- | --- |
| Created | Reserved, Pending, Paid, Cancelled, Expired | Pending |
| Reserved | Pending, Cancelled, Expired | Pending |
| Pending | Paid, Failed, Cancelled, Expired | — |
| Failed | Pending, Cancelled, Expired | Pending |
| Paid | Processing, Cancelled, Refunded | Processing, Refunded |
| Processing | Shipped, Cancelled | Shipped |
| Shipped | Delivered, Returned | Delivered, Returned |
| Delivered | Returned, Refunded | Returned, Refunded |
| Returned | Refunded | Refunded |
| Cancelled | — | — |
| Refunded | — | — |
| Expired | — | — |

پوشش: Domain (`OrderStatusValue.CanTransitionTo` و متدهای Aggregate)، Application (`OrderStatusTransitionResolverTests` — جدول کامل Resolver)، API (`AdminOrderFlowEndToEndTests` — انتقال معتبر Created→Pending و رد Pending→Processing با 409). فرانت انتقال مجاز را از `AllowedTransitions` پاسخ API می‌گیرد و جدول را hard-code نمی‌کند.

## Idempotency سفارش

کلید یکتا در بدنه است: `CheckoutFromCartCommand.IdempotencyKey` (Guid، اعتبارسنجی NotEmpty). کلید خالی 400 می‌دهد؛ تولید کلید در سرور انجام نمی‌شود (BUG-2026-1220). هدر `Idempotency-Key` فقط در مسیرهای کیف پول ادمین (`AdminWalletController`) خوانده می‌شود. callback تکراری پرداخت روی یک authority گذار تکراری نمی‌سازد (`DuplicatePaymentCallbackEndToEndTests`).

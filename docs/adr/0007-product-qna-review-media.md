# ADR-0007: پرسش و پاسخ محصول و رسانه نظرات

- وضعیت: پذیرفته‌شده
- تاریخ: 2026-12-22

## تصمیم

- **پرسش و پاسخ**: aggregate `ProductQuestion` با وضعیت‌های `Pending`، `Approved` و `Rejected` و
  مجموعه پاسخ‌ها (`ProductAnswer` با نوع نویسنده `Admin` یا `VerifiedBuyer`). ثبت پرسش فقط برای
  کاربر احراز هویت‌شده، متن ۵ تا ۵۰۰ کاراکتر و حداکثر ۵ پرسش `Pending` در ۲۴ ساعت گذشته مجاز است.
  پاسخ فقط روی پرسش `Approved` و فقط توسط ادمین یا خریدار تأییدشده (از طریق
  `IPurchaseVerificationService`) ثبت می‌شود؛ پاسخ‌ها هم صف تأیید/رد دارند و در فهرست عمومی فقط
  پاسخ‌های `Approved` نمایش داده می‌شوند. `QuestionSubmittedEvent` به ادمین‌ها اعلان می‌دهد.
- **رسانه نظر**: `ReviewMedia` رابطه نظر و رسانه با ایندکس یکتا روی `(ReviewId, MediaId)` و سقف ۵
  تصویر در `ProductReview.AttachMedia` است. آپلود از endpoint احراز هویت‌شده
  `POST /api/v1/reviews/{reviewId}/media` با فرمت‌های jpeg/png/webp و حداکثر ۵ مگابایت و از
  پایپ‌لاین `IMediaService` (شامل اسکن ClamAV) عبور می‌کند. چون `Media` وضعیت اسکن ماندگار نداشت،
  ستون `ScanStatus` (`Pending`/`Clean`/`Infected`، پیش‌فرض `Clean`) به `Media` اضافه شد؛ آپلود
  آلوده در همان پایپ‌لاین رد می‌شود و نمایش رسانه در query نظرات فقط برای `ScanStatus = Clean` است.
- **Feature flag**: همه مسیرهای پرسش و پاسخ، آپلود و پیوست رسانه نظر و بارگذاری رسانه در پاسخ
  نظرات پشت `ProductQnA` هستند. با خاموش بودن flag رفتار قبلی (بدون پرسش و پاسخ و بدون رسانه)
  حفظ می‌شود.
- **Migration**: `AddProductQuestions` (جدول‌های `ProductQuestions` و `ProductAnswers` با ایندکس
  `(ProductId, Status, CreatedAt)`) و `AddReviewMedia` (جدول `ReviewMedias` و ستون `ScanStatus`).

## گزینه‌های ردشده

- نمایش پرسش یا پاسخ `Pending` به کاربر: با الزام «همه محتوای کاربر پیش از نمایش تأیید شود» ناسازگار بود.
- استفاده از `EntityType`/`EntityId` موجود مدیا بدون ستون اسکن: امکان تشخیص رسانه اسکن‌نشده در
  نمایش وجود نداشت.

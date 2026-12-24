namespace Domain.Purchase.Services;

public sealed record PurchaseSuggestionInput(
    Guid VariantId,
    string Sku,
    string ProductName,
    Guid? SupplierId,
    string? SupplierName,
    int? LeadTimeDays,
    int OnHand,
    int Reserved,
    int Incoming,
    int SoldInWindow);

public sealed record PurchaseSuggestion(
    Guid VariantId,
    string Sku,
    string ProductName,
    Guid? SupplierId,
    string? SupplierName,
    int? LeadTimeDays,
    int OnHand,
    int Reserved,
    int Incoming,
    int SoldInWindow,
    int SalesWindowDays,
    decimal AverageDailySales,
    int SafetyDays,
    int? ReorderPoint,
    int SuggestedQuantity,
    bool LeadTimeMissing,
    string Explanation);

public static class PurchasePlanner
{
    public static PurchaseSuggestion Suggest(
        PurchaseSuggestionInput input,
        int salesWindowDays,
        int safetyDays)
    {
        var window = salesWindowDays <= 0 ? 1 : salesWindowDays;
        var safety = safetyDays < 0 ? 0 : safetyDays;
        var averageDaily = Math.Round(input.SoldInWindow / (decimal)window, 4, MidpointRounding.AwayFromZero);
        var available = input.OnHand - input.Reserved;

        if (input.SupplierId is null)
        {
            return new PurchaseSuggestion(
                input.VariantId,
                input.Sku,
                input.ProductName,
                null,
                null,
                input.LeadTimeDays,
                input.OnHand,
                input.Reserved,
                input.Incoming,
                input.SoldInWindow,
                window,
                averageDaily,
                safety,
                null,
                0,
                false,
                "بدون تأمین‌کننده؛ برای این کالا تأمین‌کننده‌ای تعیین نشده است.");
        }

        if (input.LeadTimeDays is null)
        {
            return new PurchaseSuggestion(
                input.VariantId,
                input.Sku,
                input.ProductName,
                input.SupplierId,
                input.SupplierName,
                null,
                input.OnHand,
                input.Reserved,
                input.Incoming,
                input.SoldInWindow,
                window,
                averageDaily,
                safety,
                null,
                0,
                true,
                "مدت تحویل این تأمین‌کننده ثبت نشده است؛ نقطه سفارش قابل محاسبه نیست.");
        }

        var leadTime = input.LeadTimeDays.Value < 0 ? 0 : input.LeadTimeDays.Value;
        var reorderPoint = (int)Math.Ceiling(averageDaily * (leadTime + safety));
        var stockPosition = available + input.Incoming;
        var suggested = Math.Max(0, reorderPoint - stockPosition);

        var explanation = suggested > 0
            ? $"میانگین فروش روزانه {averageDaily:0.##} در {window} روز، مدت تحویل {leadTime} روز و ایمنی {safety} روز؛ نقطه سفارش {reorderPoint}، موجودی قابل استفاده {available}، ورودی در راه {input.Incoming}، پیشنهاد {suggested}."
            : $"میانگین فروش روزانه {averageDaily:0.##} در {window} روز، مدت تحویل {leadTime} روز و ایمنی {safety} روز؛ نقطه سفارش {reorderPoint} و موجودی قابل استفاده {available} به‌همراه ورودی {input.Incoming} کافی است.";

        return new PurchaseSuggestion(
            input.VariantId,
            input.Sku,
            input.ProductName,
            input.SupplierId,
            input.SupplierName,
            leadTime,
            input.OnHand,
            input.Reserved,
            input.Incoming,
            input.SoldInWindow,
            window,
            averageDaily,
            safety,
            reorderPoint,
            suggested,
            false,
            explanation);
    }
}

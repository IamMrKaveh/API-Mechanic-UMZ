namespace Domain.Pricing.Services;

public sealed record PriceSignalInput(
    decimal CurrentPrice,
    decimal AverageDailySales,
    int AvailableStock,
    decimal? UnitCost,
    DateTime? LastAcceptedChangeAt);

public sealed record PriceGuardrailOptions(
    decimal MaxChangePercentage,
    decimal MinMarginPercentage,
    int CooldownDays,
    decimal TargetStockCoverDays,
    decimal StepPercentage);

public sealed record PriceAdvice(
    decimal SuggestedPrice,
    decimal ChangePercent,
    decimal StockCoverDays,
    string Explanation,
    bool ClampedByGuardrail);

public static class PriceAdvisor
{
    public static PriceAdvice? Suggest(
        PriceSignalInput input,
        PriceGuardrailOptions options,
        DateTime now)
    {
        if (input.CurrentPrice <= 0)
            return null;

        var targetCover = options.TargetStockCoverDays <= 0 ? 30m : options.TargetStockCoverDays;
        var stockCoverDays = input.AverageDailySales > 0
            ? Math.Round(input.AvailableStock / input.AverageDailySales, 2, MidpointRounding.AwayFromZero)
            : input.AvailableStock > 0 ? 999m : 0m;

        if (input.AverageDailySales <= 0)
            return null;

        if (input.LastAcceptedChangeAt is not null
            && options.CooldownDays > 0
            && input.LastAcceptedChangeAt.Value > now.AddDays(-options.CooldownDays))
        {
            return null;
        }

        if (stockCoverDays < targetCover)
        {
            return null;
        }

        var excessRatio = stockCoverDays / targetCover - 1m;
        var step = options.StepPercentage <= 0 ? 5m : options.StepPercentage;
        var steps = Math.Max(1m, Math.Floor(excessRatio));
        var rawPercent = step * steps;
        var desiredPercent = Math.Min(options.MaxChangePercentage, rawPercent);
        var cappedByMaxChange = rawPercent > options.MaxChangePercentage;

        var rawPrice = decimal.Round(
            input.CurrentPrice * (1m - desiredPercent / 100m),
            0,
            MidpointRounding.AwayFromZero);

        var clamped = cappedByMaxChange;
        var suggested = rawPrice;

        var floorByChange = decimal.Round(
            input.CurrentPrice * (1m - options.MaxChangePercentage / 100m),
            0,
            MidpointRounding.AwayFromZero);

        if (suggested < floorByChange)
        {
            suggested = floorByChange;
            clamped = true;
        }

        if (input.UnitCost is > 0 && options.MinMarginPercentage > 0 && options.MinMarginPercentage < 100)
        {
            var marginFloor = decimal.Round(
                input.UnitCost.Value / (1m - options.MinMarginPercentage / 100m),
                0,
                MidpointRounding.AwayFromZero);

            if (suggested < marginFloor)
            {
                suggested = marginFloor;
                clamped = true;
            }
        }

        if (suggested >= input.CurrentPrice)
            return null;

        var changePercent = decimal.Round(
            (input.CurrentPrice - suggested) / input.CurrentPrice * 100m,
            2,
            MidpointRounding.AwayFromZero);

        var marginText = input.UnitCost is > 0
            ? $"حاشیه سود پس از تغییر {decimal.Round((suggested - input.UnitCost.Value) / suggested * 100m, 1, MidpointRounding.AwayFromZero)}٪"
            : "بهای تمام‌شده ثبت نشده است؛ کف قیمت فقط با سقف تغییر محدود شد";

        var explanation =
            $"پوشش موجودی {stockCoverDays:0.#} روز در برابر هدف {targetCover:0.#} روز با میانگین فروش روزانه {input.AverageDailySales:0.##}؛ کاهش {changePercent:0.##}٪ پیشنهاد می‌شود. {marginText}.";

        if (clamped)
            explanation += " پیشنهاد با محدودیت‌های محافظ (سقف تغییر یا کف حاشیه) هم‌تراز شد.";

        return new PriceAdvice(suggested, changePercent, stockCoverDays, explanation, clamped);
    }

    public static string? ValidateChange(
        decimal currentPrice,
        decimal suggestedPrice,
        decimal? unitCost,
        PriceGuardrailOptions options)
    {
        if (currentPrice <= 0 || suggestedPrice <= 0)
            return "قیمت پیشنهاد باید بزرگ‌تر از صفر باشد.";

        if (suggestedPrice >= currentPrice)
            return "پیشنهاد قیمت فقط کاهش قیمت را مجاز می‌داند.";

        var changePercent = (currentPrice - suggestedPrice) / currentPrice * 100m;
        if (changePercent > options.MaxChangePercentage)
            return $"میزان تغییر {changePercent:0.##}٪ از سقف مجاز {options.MaxChangePercentage:0.##}٪ بیشتر است.";

        if (unitCost is > 0 && options.MinMarginPercentage > 0 && options.MinMarginPercentage < 100)
        {
            var margin = (suggestedPrice - unitCost.Value) / suggestedPrice * 100m;
            if (margin < options.MinMarginPercentage)
                return $"حاشیه سود {margin:0.##}٪ از کف مجاز {options.MinMarginPercentage:0.##}٪ کمتر است.";
        }

        return null;
    }

    public static string? ValidateCooldown(DateTime? lastAcceptedChangeAt, int cooldownDays, DateTime now)
    {
        if (cooldownDays <= 0 || lastAcceptedChangeAt is null)
            return null;

        if (lastAcceptedChangeAt.Value > now.AddDays(-cooldownDays))
            return $"برای این کالا در {cooldownDays} روز گذشته تغییر قیمت اعمال شده است.";

        return null;
    }
}

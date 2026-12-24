using Domain.Pricing.Enums;
using Domain.Pricing.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Domain.Pricing.Aggregates;

public sealed class PriceSuggestion : AggregateRoot<PriceSuggestionId>
{
    private PriceSuggestion()
    { }

    public VariantId VariantId { get; private set; } = default!;
    public decimal CurrentPrice { get; private set; }
    public decimal SuggestedPrice { get; private set; }
    public PriceSuggestionStatus Status { get; private set; }
    public string Explanation { get; private set; } = string.Empty;
    public decimal AverageDailySales { get; private set; }
    public decimal StockCoverDays { get; private set; }
    public int SalesWindowDays { get; private set; }
    public decimal? UnitCost { get; private set; }
    public Guid? CampaignId { get; private set; }
    public string? RejectionReason { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? DecidedAt { get; private set; }
    public Guid? DecidedBy { get; private set; }

    public static PriceSuggestion Create(
        VariantId variantId,
        decimal currentPrice,
        decimal suggestedPrice,
        string explanation,
        decimal averageDailySales,
        decimal stockCoverDays,
        int salesWindowDays,
        decimal? unitCost,
        DateTime now)
    {
        if (variantId is null)
            throw new DomainException("واریانت پیشنهاد قیمت الزامی است.");

        if (currentPrice <= 0 || suggestedPrice <= 0)
            throw new DomainException("قیمت پیشنهاد باید بزرگ‌تر از صفر باشد.");

        if (suggestedPrice >= currentPrice)
            throw new DomainException("پیشنهاد قیمت فقط کاهش قیمت را پیشنهاد می‌کند.");

        return new PriceSuggestion
        {
            Id = PriceSuggestionId.NewId(),
            VariantId = variantId,
            CurrentPrice = currentPrice,
            SuggestedPrice = suggestedPrice,
            Status = PriceSuggestionStatus.Pending,
            Explanation = explanation,
            AverageDailySales = averageDailySales,
            StockCoverDays = stockCoverDays,
            SalesWindowDays = salesWindowDays,
            UnitCost = unitCost,
            CreatedAt = now
        };
    }

    public void Accept(Guid campaignId, Guid? decidedBy, DateTime now)
    {
        if (Status != PriceSuggestionStatus.Pending)
            throw new DomainException("این پیشنهاد قبلاً بررسی شده است.");

        if (campaignId == Guid.Empty)
            throw new DomainException("کمپین حاصل از پیشنهاد قیمت الزامی است.");

        Status = PriceSuggestionStatus.Accepted;
        CampaignId = campaignId;
        DecidedBy = decidedBy;
        DecidedAt = now;
        IncrementVersion();
    }

    public void Reject(string reason, Guid? decidedBy, DateTime now)
    {
        if (Status != PriceSuggestionStatus.Pending)
            throw new DomainException("این پیشنهاد قبلاً بررسی شده است.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("علت رد پیشنهاد قیمت الزامی است.");

        Status = PriceSuggestionStatus.Rejected;
        RejectionReason = reason.Trim();
        DecidedBy = decidedBy;
        DecidedAt = now;
        IncrementVersion();
    }
}

using Domain.Tax.ValueObjects;

namespace Domain.Tax.Aggregates;

public sealed class TaxRate : AggregateRoot<TaxRateId>
{
    private TaxRate()
    { }

    public TaxCategoryId TaxCategoryId { get; private set; } = default!;
    public decimal Percentage { get; private set; }
    public DateTime EffectiveFrom { get; private set; }
    public DateTime? EffectiveTo { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static TaxRate Create(
        TaxCategoryId taxCategoryId,
        decimal percentage,
        DateTime effectiveFrom,
        DateTime? effectiveTo,
        DateTime now)
    {
        ArgumentNullException.ThrowIfNull(taxCategoryId);

        if (percentage < 0 || percentage > 100)
            throw new DomainException("درصد مالیات باید بین ۰ تا ۱۰۰ باشد.");

        if (effectiveTo.HasValue && effectiveTo.Value <= effectiveFrom)
            throw new DomainException("تاریخ پایان اثر باید بعد از تاریخ شروع اثر باشد.");

        return new TaxRate
        {
            Id = TaxRateId.NewId(),
            TaxCategoryId = taxCategoryId,
            Percentage = decimal.Round(percentage, 4),
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            CreatedAt = now
        };
    }
}

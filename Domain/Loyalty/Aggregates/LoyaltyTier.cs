using Domain.Loyalty.ValueObjects;

namespace Domain.Loyalty.Aggregates;

public sealed class LoyaltyTier : AggregateRoot<LoyaltyTierId>
{
    private LoyaltyTier()
    { }

    public string Name { get; private set; } = string.Empty;
    public decimal MinSpend { get; private set; }
    public decimal EarnMultiplier { get; private set; }
    public bool FreeShipping { get; private set; }
    public int EarlyCampaignAccessHours { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static LoyaltyTier Create(
        string name,
        decimal minSpend,
        decimal earnMultiplier,
        bool freeShipping,
        int earlyCampaignAccessHours,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("نام سطح وفاداری الزامی است.");

        if (minSpend < 0)
            throw new DomainException("حداقل خرید سطح نمی‌تواند منفی باشد.");

        if (earnMultiplier <= 0)
            throw new DomainException("ضریب امتیاز باید بزرگ‌تر از صفر باشد.");

        if (earlyCampaignAccessHours < 0)
            throw new DomainException("ساعت دسترسی زودهنگام نمی‌تواند منفی باشد.");

        return new LoyaltyTier
        {
            Id = LoyaltyTierId.NewId(),
            Name = name.Trim(),
            MinSpend = minSpend,
            EarnMultiplier = earnMultiplier,
            FreeShipping = freeShipping,
            EarlyCampaignAccessHours = earlyCampaignAccessHours,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(
        string name,
        decimal minSpend,
        decimal earnMultiplier,
        bool freeShipping,
        int earlyCampaignAccessHours,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("نام سطح وفاداری الزامی است.");

        if (minSpend < 0)
            throw new DomainException("حداقل خرید سطح نمی‌تواند منفی باشد.");

        if (earnMultiplier <= 0)
            throw new DomainException("ضریب امتیاز باید بزرگ‌تر از صفر باشد.");

        if (earlyCampaignAccessHours < 0)
            throw new DomainException("ساعت دسترسی زودهنگام نمی‌تواند منفی باشد.");

        Name = name.Trim();
        MinSpend = minSpend;
        EarnMultiplier = earnMultiplier;
        FreeShipping = freeShipping;
        EarlyCampaignAccessHours = earlyCampaignAccessHours;
        UpdatedAt = now;
        IncrementVersion();
    }

    public void Deactivate(DateTime now)
    {
        if (!IsActive)
            return;

        IsActive = false;
        UpdatedAt = now;
        IncrementVersion();
    }
}

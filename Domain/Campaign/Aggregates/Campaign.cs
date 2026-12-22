using Domain.Campaign.Entities;
using Domain.Campaign.Enums;
using Domain.Campaign.Events;
using Domain.Campaign.ValueObjects;

namespace Domain.Campaign.Aggregates;

public sealed class Campaign : AggregateRoot<CampaignId>
{
    private readonly List<CampaignTarget> _targets = [];
    private readonly List<CampaignQuota> _quotas = [];

    private Campaign()
    { }

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public CampaignStatus Status { get; private set; }
    public DateTime StartAt { get; private set; }
    public DateTime EndAt { get; private set; }
    public int Priority { get; private set; }
    public CampaignDiscountType DiscountType { get; private set; }
    public decimal DiscountValue { get; private set; }
    public int? PerUserLimit { get; private set; }
    public bool AllowDiscountCodes { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyList<CampaignTarget> Targets => _targets.AsReadOnly();
    public IReadOnlyList<CampaignQuota> Quotas => _quotas.AsReadOnly();

    public bool IsActiveAt(DateTime now)
        => Status is CampaignStatus.Active or CampaignStatus.Scheduled
            && StartAt <= now
            && EndAt > now;

    public static Campaign Create(
        string name,
        string? description,
        DateTime startAt,
        DateTime endAt,
        int priority,
        CampaignDiscountType discountType,
        decimal discountValue,
        int? perUserLimit,
        bool allowDiscountCodes,
        IReadOnlyCollection<(CampaignTargetType Type, Guid TargetId)> targets,
        IReadOnlyCollection<(Guid VariantId, int Quota)> quotas,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("نام کمپین الزامی است.");

        if (endAt <= startAt)
            throw new DomainException("تاریخ پایان کمپین باید بعد از تاریخ شروع باشد.");

        if (discountValue <= 0)
            throw new DomainException("مقدار تخفیف کمپین باید بزرگ‌تر از صفر باشد.");

        if (discountType == CampaignDiscountType.Percentage && discountValue > 100)
            throw new DomainException("درصد تخفیف کمپین نمی‌تواند بیش از ۱۰۰ باشد.");

        if (perUserLimit is <= 0)
            throw new DomainException("محدودیت هر کاربر باید بزرگ‌تر از صفر باشد.");

        if (targets.Count == 0)
            throw new DomainException("حداقل یک هدف برای کمپین الزامی است.");

        var campaign = new Campaign
        {
            Id = CampaignId.NewId(),
            Name = name.Trim(),
            Description = description?.Trim(),
            Status = CampaignStatus.Scheduled,
            StartAt = startAt,
            EndAt = endAt,
            Priority = priority,
            DiscountType = discountType,
            DiscountValue = discountValue,
            PerUserLimit = perUserLimit,
            AllowDiscountCodes = allowDiscountCodes,
            CreatedAt = now,
            UpdatedAt = now
        };

        campaign._targets.AddRange(targets.Select(t => CampaignTarget.Create(t.Type, t.TargetId)));

        foreach (var quota in quotas)
        {
            if (quota.Quota <= 0)
                throw new DomainException("سهمیه کمپین باید بزرگ‌تر از صفر باشد.");

            campaign._quotas.Add(CampaignQuota.Create(
                campaign.Id,
                Domain.Variant.ValueObjects.VariantId.From(quota.VariantId),
                quota.Quota));
        }

        campaign.RaiseDomainEvent(new CampaignCreatedEvent(campaign.Id, campaign.Name, startAt, endAt));

        return campaign;
    }

    public decimal CalculatePrice(decimal normalPrice)
    {
        if (normalPrice <= 0)
            return normalPrice;

        var discounted = DiscountType == CampaignDiscountType.Percentage
            ? normalPrice - (normalPrice * DiscountValue / 100m)
            : DiscountValue;

        var rounded = Math.Round(discounted, 0);

        if (rounded <= 0)
            return normalPrice;

        return rounded > normalPrice ? normalPrice : rounded;
    }

    public void MarkStarted(DateTime now)
    {
        if (Status != CampaignStatus.Scheduled)
            throw new DomainException("فقط کمپین زمان‌بندی‌شده قابل شروع است.");

        Status = CampaignStatus.Active;
        UpdatedAt = now;

        RaiseDomainEvent(new CampaignStartedEvent(Id, Name, StartAt, EndAt));
    }

    public void MarkEnded(DateTime now)
    {
        if (Status is CampaignStatus.Ended or CampaignStatus.Cancelled)
            return;

        Status = CampaignStatus.Ended;
        UpdatedAt = now;

        RaiseDomainEvent(new CampaignEndedEvent(Id, Name, EndAt));
    }

    public void Cancel(DateTime now)
    {
        if (Status == CampaignStatus.Cancelled)
            return;

        Status = CampaignStatus.Cancelled;
        UpdatedAt = now;

        RaiseDomainEvent(new CampaignEndedEvent(Id, Name, EndAt));
    }
}

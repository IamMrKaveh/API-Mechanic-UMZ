using Domain.Risk.ValueObjects;
using SharedKernel.Exceptions;

namespace Domain.Risk.Aggregates;

public sealed class RiskSettings : AggregateRoot<RiskSettingsId>
{
    private RiskSettings()
    { }

    public int HoldThreshold { get; private set; }
    public int MinimumLabelledOutcomes { get; private set; }
    public int RetentionDays { get; private set; }
    public bool ModelOperative { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static RiskSettings Create(
        int holdThreshold,
        int minimumLabelledOutcomes,
        int retentionDays,
        bool modelOperative,
        DateTime now)
    {
        var settings = new RiskSettings
        {
            Id = RiskSettingsId.NewId(),
            CreatedAt = now
        };

        settings.Update(holdThreshold, minimumLabelledOutcomes, retentionDays, modelOperative, now);

        return settings;
    }

    public void Update(
        int holdThreshold,
        int minimumLabelledOutcomes,
        int retentionDays,
        bool modelOperative,
        DateTime now)
    {
        if (holdThreshold is < 0 or > 100)
            throw new DomainException("آستانه نگهداری ریسک باید بین ۰ تا ۱۰۰ باشد.");

        if (minimumLabelledOutcomes < 1)
            throw new DomainException("حداقل تعداد تصمیم‌های برچسب‌دار برای آموزش مدل باید حداقل ۱ باشد.");

        if (retentionDays < 1)
            throw new DomainException("مدت نگهداری داده‌های ریسک باید حداقل ۱ روز باشد.");

        HoldThreshold = holdThreshold;
        MinimumLabelledOutcomes = minimumLabelledOutcomes;
        RetentionDays = retentionDays;
        ModelOperative = modelOperative;
        UpdatedAt = now;
        IncrementVersion();
    }
}

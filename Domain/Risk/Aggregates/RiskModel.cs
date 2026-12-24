using Domain.Risk.Entities;
using Domain.Risk.ValueObjects;
using SharedKernel.Exceptions;

namespace Domain.Risk.Aggregates;

public sealed class RiskModel : AggregateRoot<RiskModelId>
{
    private readonly List<RiskModelCoefficient> _coefficients = [];

    private RiskModel()
    { }

    public int VersionNumber { get; private set; }
    public decimal Intercept { get; private set; }
    public decimal Precision { get; private set; }
    public decimal Recall { get; private set; }
    public int SampleCount { get; private set; }
    public int FraudSampleCount { get; private set; }
    public bool IsOperative { get; private set; }
    public DateTime TrainedAt { get; private set; }
    public DateTime? PromotedAt { get; private set; }

    public IReadOnlyCollection<RiskModelCoefficient> Coefficients => _coefficients.AsReadOnly();

    public string Label => $"model-v{VersionNumber}";

    public static RiskModel Create(
        int version,
        decimal intercept,
        IReadOnlyCollection<RiskModelCoefficient> coefficients,
        decimal precision,
        decimal recall,
        int sampleCount,
        int fraudSampleCount,
        DateTime now)
    {
        if (version < 1)
            throw new DomainException("شماره نسخه مدل ریسک باید حداقل ۱ باشد.");

        ArgumentNullException.ThrowIfNull(coefficients);

        if (coefficients.Count == 0)
            throw new DomainException("مدل ریسک باید حداقل یک ضریب داشته باشد.");

        if (precision is < 0 or > 1)
            throw new DomainException("دقت مدل ریسک باید بین ۰ تا ۱ باشد.");

        if (recall is < 0 or > 1)
            throw new DomainException("بازخوانی مدل ریسک باید بین ۰ تا ۱ باشد.");

        if (sampleCount < 1)
            throw new DomainException("تعداد نمونه‌های آموزش مدل ریسک باید حداقل ۱ باشد.");

        if (fraudSampleCount < 0 || fraudSampleCount > sampleCount)
            throw new DomainException("تعداد نمونه‌های تقلب مدل ریسک نامعتبر است.");

        var model = new RiskModel
        {
            Id = RiskModelId.NewId(),
            VersionNumber = version,
            Intercept = intercept,
            Precision = precision,
            Recall = recall,
            SampleCount = sampleCount,
            FraudSampleCount = fraudSampleCount,
            IsOperative = false,
            TrainedAt = now
        };

        model._coefficients.AddRange(coefficients);

        return model;
    }

    public void Promote(DateTime now)
    {
        if (IsOperative)
            return;

        IsOperative = true;
        PromotedAt = now;
        IncrementVersion();
    }

    public void Demote()
    {
        if (!IsOperative)
            return;

        IsOperative = false;
        PromotedAt = null;
        IncrementVersion();
    }

    public decimal WeightOf(string feature)
        => _coefficients.FirstOrDefault(c => c.Feature == feature)?.Weight ?? 0m;
}

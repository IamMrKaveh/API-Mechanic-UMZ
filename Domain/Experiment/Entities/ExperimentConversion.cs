using Domain.Experiment.ValueObjects;

namespace Domain.Experiment.Entities;

public sealed class ExperimentConversion : Entity<ExperimentConversionId>
{
    private ExperimentConversion()
    { }

    public ExperimentId ExperimentId { get; private set; } = default!;
    public string SubjectKey { get; private set; } = string.Empty;
    public string VariantKey { get; private set; } = string.Empty;
    public Guid OrderId { get; private set; }
    public decimal Revenue { get; private set; }
    public DateTime ConvertedAt { get; private set; }

    public static ExperimentConversion Create(
        ExperimentId experimentId,
        string subjectKey,
        string variantKey,
        Guid orderId,
        decimal revenue,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(subjectKey))
            throw new DomainException("شناسه سوژه الزامی است.");

        if (string.IsNullOrWhiteSpace(variantKey))
            throw new DomainException("کلید واریانت الزامی است.");

        if (orderId == Guid.Empty)
            throw new DomainException("شناسه سفارش الزامی است.");

        return new ExperimentConversion
        {
            Id = ExperimentConversionId.NewId(),
            ExperimentId = experimentId,
            SubjectKey = subjectKey,
            VariantKey = variantKey,
            OrderId = orderId,
            Revenue = revenue,
            ConvertedAt = now
        };
    }
}

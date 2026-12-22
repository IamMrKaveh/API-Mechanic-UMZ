namespace Domain.Experiment.ValueObjects;

public sealed record ExperimentVariant
{
    public string Key { get; }
    public int Weight { get; }

    private ExperimentVariant(string key, int weight)
    {
        Key = key;
        Weight = weight;
    }

    public static ExperimentVariant Create(string key, int weight)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new DomainException("کلید واریانت الزامی است.");

        var normalized = key.Trim().ToLowerInvariant();

        if (normalized.Length is < 1 or > 32)
            throw new DomainException("کلید واریانت باید بین ۱ تا ۳۲ کاراکتر باشد.");

        if (weight is < 1 or > 100)
            throw new DomainException("وزن واریانت باید بین ۱ تا ۱۰۰ باشد.");

        return new ExperimentVariant(normalized, weight);
    }
}

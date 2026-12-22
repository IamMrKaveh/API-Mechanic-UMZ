using System.Text.RegularExpressions;

namespace Domain.Experiment.ValueObjects;

public sealed partial record ExperimentKey
{
    public string Value { get; }

    private ExperimentKey(string value) => Value = value;

    [GeneratedRegex("^[a-z0-9][a-z0-9-_]{2,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();

    public static ExperimentKey Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("کلید آزمایش الزامی است.");

        var normalized = value.Trim().ToLowerInvariant();

        if (!KeyPattern().IsMatch(normalized))
            throw new DomainException("کلید آزمایش باید ۳ تا ۶۴ کاراکتر از حروف کوچک، عدد، خط تیره یا زیرخط باشد.");

        return new ExperimentKey(normalized);
    }

    public override string ToString() => Value;
}

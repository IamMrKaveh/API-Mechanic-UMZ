using SharedKernel.Exceptions;

namespace Domain.Risk.Entities;

public sealed class RiskFactor
{
    public string Code { get; private init; } = string.Empty;
    public string Label { get; private init; } = string.Empty;
    public int Points { get; private init; }
    public string Description { get; private init; } = string.Empty;

    private RiskFactor()
    { }

    public static RiskFactor Create(string code, string label, int points, string description)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("کد عامل ریسک الزامی است.");

        if (string.IsNullOrWhiteSpace(label))
            throw new DomainException("عنوان عامل ریسک الزامی است.");

        if (points <= 0)
            throw new DomainException("امتیاز عامل ریسک باید بزرگ‌تر از صفر باشد.");

        return new RiskFactor
        {
            Code = code.Trim(),
            Label = label.Trim(),
            Points = points,
            Description = description.Trim()
        };
    }
}

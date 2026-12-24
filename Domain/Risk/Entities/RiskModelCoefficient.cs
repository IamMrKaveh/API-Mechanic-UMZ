using SharedKernel.Exceptions;

namespace Domain.Risk.Entities;

public sealed class RiskModelCoefficient
{
    public string Feature { get; private init; } = string.Empty;
    public decimal Weight { get; private init; }

    private RiskModelCoefficient()
    { }

    public static RiskModelCoefficient Create(string feature, decimal weight)
    {
        if (string.IsNullOrWhiteSpace(feature))
            throw new DomainException("نام ویژگی مدل ریسک الزامی است.");

        return new RiskModelCoefficient
        {
            Feature = feature.Trim(),
            Weight = weight
        };
    }
}

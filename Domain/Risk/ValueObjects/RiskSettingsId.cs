using SharedKernel.ValueObjects;

namespace Domain.Risk.ValueObjects;

public sealed record RiskSettingsId : StronglyTypedId<RiskSettingsId>
{
    private RiskSettingsId(Guid value) : base(value) { }

    public static implicit operator Guid(RiskSettingsId id) => id.Value;
}

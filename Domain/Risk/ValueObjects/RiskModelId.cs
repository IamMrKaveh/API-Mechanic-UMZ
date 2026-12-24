using SharedKernel.ValueObjects;

namespace Domain.Risk.ValueObjects;

public sealed record RiskModelId : StronglyTypedId<RiskModelId>
{
    private RiskModelId(Guid value) : base(value) { }

    public static implicit operator Guid(RiskModelId id) => id.Value;
}

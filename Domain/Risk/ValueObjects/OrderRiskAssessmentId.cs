using SharedKernel.ValueObjects;

namespace Domain.Risk.ValueObjects;

public sealed record OrderRiskAssessmentId : StronglyTypedId<OrderRiskAssessmentId>
{
    private OrderRiskAssessmentId(Guid value) : base(value) { }

    public static implicit operator Guid(OrderRiskAssessmentId id) => id.Value;
}

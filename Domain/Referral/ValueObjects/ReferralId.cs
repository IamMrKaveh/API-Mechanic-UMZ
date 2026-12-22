namespace Domain.Referral.ValueObjects;

public sealed record ReferralId : StronglyTypedId<ReferralId>
{
    private ReferralId(Guid value) : base(value) { }

    public static implicit operator Guid(ReferralId id) => id.Value;

    public override string ToString() => Value.ToString();
}

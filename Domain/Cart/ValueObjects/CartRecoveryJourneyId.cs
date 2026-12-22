namespace Domain.Cart.ValueObjects;

public sealed record CartRecoveryJourneyId : StronglyTypedId<CartRecoveryJourneyId>
{
    private CartRecoveryJourneyId(Guid value) : base(value) { }

    public static implicit operator Guid(CartRecoveryJourneyId id) => id.Value;

    public override string ToString() => Value.ToString();
}

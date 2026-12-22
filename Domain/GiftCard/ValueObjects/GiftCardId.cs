namespace Domain.GiftCard.ValueObjects;

public sealed record GiftCardId : StronglyTypedId<GiftCardId>
{
    private GiftCardId(Guid value) : base(value) { }

    public static implicit operator Guid(GiftCardId id) => id.Value;

    public override string ToString() => Value.ToString();
}

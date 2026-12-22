namespace Domain.ProductQnA.ValueObjects;

public sealed record AnswerId : StronglyTypedId<AnswerId>
{
    private AnswerId(Guid value) : base(value) { }

    public static implicit operator Guid(AnswerId id) => id.Value;

    public override string ToString() => Value.ToString();
}

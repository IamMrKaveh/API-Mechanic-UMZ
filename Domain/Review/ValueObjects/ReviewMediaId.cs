namespace Domain.Review.ValueObjects;

public sealed record ReviewMediaId : StronglyTypedId<ReviewMediaId>
{
    private ReviewMediaId(Guid value) : base(value) { }

    public static implicit operator Guid(ReviewMediaId id) => id.Value;

    public override string ToString() => Value.ToString();
}

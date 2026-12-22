namespace Domain.ProductQnA.ValueObjects;

public sealed record QuestionId : StronglyTypedId<QuestionId>
{
    private QuestionId(Guid value) : base(value) { }

    public static implicit operator Guid(QuestionId id) => id.Value;

    public override string ToString() => Value.ToString();
}

namespace Domain.ProductQnA.ValueObjects;

public sealed class QuestionStatus : ValueObject
{
    public string Value { get; private set; } = default!;
    public string DisplayName { get; private set; } = default!;

    private QuestionStatus()
    { }

    private QuestionStatus(string value, string displayName)
    {
        Value = value;
        DisplayName = displayName;
    }

    public static readonly QuestionStatus Pending = new("Pending", "در انتظار تأیید");
    public static readonly QuestionStatus Approved = new("Approved", "تأیید شده");
    public static readonly QuestionStatus Rejected = new("Rejected", "رد شده");

    public static QuestionStatus From(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("QuestionStatus value cannot be empty.");

        return value.Trim() switch
        {
            "Pending" => Pending,
            "Approved" => Approved,
            "Rejected" => Rejected,
            _ => throw new DomainException($"Unknown QuestionStatus value '{value}'.")
        };
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => DisplayName;

    public static implicit operator string(QuestionStatus status) => status.Value;
}

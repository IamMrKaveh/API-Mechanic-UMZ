namespace Domain.Notification.ValueObjects;

public sealed record PushSubscriptionId : StronglyTypedId<PushSubscriptionId>
{
    private PushSubscriptionId(Guid value) : base(value) { }

    public static implicit operator Guid(PushSubscriptionId id) => id.Value;

    public override string ToString() => Value.ToString();
}

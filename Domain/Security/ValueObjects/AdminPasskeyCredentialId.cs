namespace Domain.Security.ValueObjects;

public sealed record AdminPasskeyCredentialId : StronglyTypedId<AdminPasskeyCredentialId>
{
    private AdminPasskeyCredentialId(Guid value) : base(value) { }

    public static implicit operator Guid(AdminPasskeyCredentialId id) => id.Value;

    public override string ToString() => Value.ToString();
}

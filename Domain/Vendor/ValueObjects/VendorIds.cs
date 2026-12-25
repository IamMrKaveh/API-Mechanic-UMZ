namespace Domain.Vendor.ValueObjects;

public sealed record VendorId : StronglyTypedId<VendorId>
{
    private VendorId(Guid value) : base(value) { }

    public static implicit operator Guid(VendorId id) => id.Value;
}

public sealed record VendorMemberId : StronglyTypedId<VendorMemberId>
{
    private VendorMemberId(Guid value) : base(value) { }

    public static implicit operator Guid(VendorMemberId id) => id.Value;
}

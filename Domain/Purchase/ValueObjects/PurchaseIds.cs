using SharedKernel.ValueObjects;

namespace Domain.Purchase.ValueObjects;

public sealed record SupplierId : StronglyTypedId<SupplierId>
{
    private SupplierId(Guid value) : base(value) { }

    public static implicit operator Guid(SupplierId id) => id.Value;
}

public sealed record PurchaseOrderId : StronglyTypedId<PurchaseOrderId>
{
    private PurchaseOrderId(Guid value) : base(value) { }

    public static implicit operator Guid(PurchaseOrderId id) => id.Value;
}

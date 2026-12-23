namespace Domain.Tax.ValueObjects;

public sealed record TaxCategoryId : StronglyTypedId<TaxCategoryId>
{
    private TaxCategoryId(Guid value) : base(value) { }

    public static implicit operator Guid(TaxCategoryId id) => id.Value;
}

public sealed record TaxRateId : StronglyTypedId<TaxRateId>
{
    private TaxRateId(Guid value) : base(value) { }

    public static implicit operator Guid(TaxRateId id) => id.Value;
}

public sealed record InvoiceId : StronglyTypedId<InvoiceId>
{
    private InvoiceId(Guid value) : base(value) { }

    public static implicit operator Guid(InvoiceId id) => id.Value;
}

public sealed record InvoiceLineId : StronglyTypedId<InvoiceLineId>
{
    private InvoiceLineId(Guid value) : base(value) { }

    public static implicit operator Guid(InvoiceLineId id) => id.Value;
}

public sealed record InvoiceSequenceId : StronglyTypedId<InvoiceSequenceId>
{
    private InvoiceSequenceId(Guid value) : base(value) { }

    public static implicit operator Guid(InvoiceSequenceId id) => id.Value;
}

public sealed record SellerIdentityId : StronglyTypedId<SellerIdentityId>
{
    private SellerIdentityId(Guid value) : base(value) { }

    public static implicit operator Guid(SellerIdentityId id) => id.Value;
}

using SharedKernel.ValueObjects;

namespace Domain.Loyalty.ValueObjects;

public sealed record LoyaltyEntryId : StronglyTypedId<LoyaltyEntryId>
{
    private LoyaltyEntryId(Guid value) : base(value) { }

    public static implicit operator Guid(LoyaltyEntryId id) => id.Value;
}

public sealed record LoyaltyTierId : StronglyTypedId<LoyaltyTierId>
{
    private LoyaltyTierId(Guid value) : base(value) { }

    public static implicit operator Guid(LoyaltyTierId id) => id.Value;
}

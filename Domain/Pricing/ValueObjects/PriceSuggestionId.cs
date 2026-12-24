using SharedKernel.ValueObjects;

namespace Domain.Pricing.ValueObjects;

public sealed record PriceSuggestionId : StronglyTypedId<PriceSuggestionId>
{
    private PriceSuggestionId(Guid value) : base(value) { }

    public static implicit operator Guid(PriceSuggestionId id) => id.Value;
}

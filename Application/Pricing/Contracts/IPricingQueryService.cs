using Application.Pricing.Features.Shared;

namespace Application.Pricing.Contracts;

public interface IPricingQueryService
{
    Task<IReadOnlyList<PriceSuggestionDto>> GetSuggestionsAsync(CancellationToken ct = default);
}

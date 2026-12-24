using Domain.Pricing.Aggregates;
using Domain.Pricing.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Domain.Pricing.Interfaces;

public interface IPriceSuggestionRepository
{
    Task<IReadOnlyList<PriceSuggestion>> ListAsync(CancellationToken ct = default);

    Task<PriceSuggestion?> GetByIdAsync(PriceSuggestionId id, CancellationToken ct = default);

    Task AddAsync(PriceSuggestion suggestion, CancellationToken ct = default);

    void Update(PriceSuggestion suggestion);

    Task<bool> HasPendingForVariantAsync(VariantId variantId, CancellationToken ct = default);

    Task<DateTime?> GetLastAcceptedAtAsync(VariantId variantId, CancellationToken ct = default);
}

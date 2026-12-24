using Domain.Pricing.Aggregates;
using Domain.Pricing.Interfaces;
using Domain.Pricing.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Infrastructure.Pricing.Repositories;

public sealed class PriceSuggestionRepository(DBContext context) : IPriceSuggestionRepository
{
    public async Task<IReadOnlyList<PriceSuggestion>> ListAsync(CancellationToken ct = default)
        => await context.PriceSuggestions
            .AsNoTracking()
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);

    public Task<PriceSuggestion?> GetByIdAsync(PriceSuggestionId id, CancellationToken ct = default)
        => context.PriceSuggestions.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task AddAsync(PriceSuggestion suggestion, CancellationToken ct = default)
        => await context.PriceSuggestions.AddAsync(suggestion, ct);

    public void Update(PriceSuggestion suggestion)
        => context.PriceSuggestions.Update(suggestion);

    public Task<bool> HasPendingForVariantAsync(VariantId variantId, CancellationToken ct = default)
        => context.PriceSuggestions.AnyAsync(
            s => s.VariantId == variantId && s.Status == Domain.Pricing.Enums.PriceSuggestionStatus.Pending,
            ct);

    public async Task<DateTime?> GetLastAcceptedAtAsync(VariantId variantId, CancellationToken ct = default)
        => await context.PriceSuggestions
            .AsNoTracking()
            .Where(s => s.VariantId == variantId && s.Status == Domain.Pricing.Enums.PriceSuggestionStatus.Accepted)
            .OrderByDescending(s => s.DecidedAt)
            .Select(s => s.DecidedAt)
            .FirstOrDefaultAsync(ct);
}

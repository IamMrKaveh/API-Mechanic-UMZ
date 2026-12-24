using Domain.Loyalty.Aggregates;
using Domain.Loyalty.Entities;
using Domain.Loyalty.Enums;
using Domain.Loyalty.ValueObjects;

namespace Domain.Loyalty.Interfaces;

public interface ILoyaltyRepository
{
    Task<IReadOnlyList<LoyaltyEntry>> ListByUserAsync(Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<LoyaltyEntry>> ListByOrderAsync(Guid orderId, CancellationToken ct = default);

    Task<bool> ExistsAsync(LoyaltyEntryReason reason, string reference, CancellationToken ct = default);

    Task AddAsync(LoyaltyEntry entry, CancellationToken ct = default);

    Task AddRangeAsync(IEnumerable<LoyaltyEntry> entries, CancellationToken ct = default);

    Task<IReadOnlyList<LoyaltyTier>> ListTiersAsync(CancellationToken ct = default);

    Task<LoyaltyTier?> GetTierByIdAsync(LoyaltyTierId id, CancellationToken ct = default);

    Task AddTierAsync(LoyaltyTier tier, CancellationToken ct = default);

    void UpdateTier(LoyaltyTier tier);

    Task<decimal> GetEligibleSpendAsync(Guid userId, DateTime since, CancellationToken ct = default);

    Task<IReadOnlyList<Guid>> ListUsersWithExpiringPointsAsync(DateTime now, CancellationToken ct = default);
}

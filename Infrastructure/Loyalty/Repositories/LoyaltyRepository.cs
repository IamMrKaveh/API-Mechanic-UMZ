using Domain.Loyalty.Aggregates;
using Domain.Loyalty.Entities;
using Domain.Loyalty.Enums;
using Domain.Loyalty.Interfaces;
using Domain.Loyalty.ValueObjects;

namespace Infrastructure.Loyalty.Repositories;

public sealed class LoyaltyRepository(DBContext context) : ILoyaltyRepository
{
    public async Task<IReadOnlyList<LoyaltyEntry>> ListByUserAsync(Guid userId, CancellationToken ct = default)
        => await context.LoyaltyEntries
            .Where(e => e.UserId == userId)
            .OrderBy(e => e.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<LoyaltyEntry>> ListByOrderAsync(Guid orderId, CancellationToken ct = default)
        => await context.LoyaltyEntries
            .Where(e => e.OrderId == orderId)
            .OrderBy(e => e.CreatedAt)
            .ToListAsync(ct);

    public Task<bool> ExistsAsync(
        LoyaltyEntryReason reason,
        string reference,
        CancellationToken ct = default)
        => context.LoyaltyEntries.AnyAsync(e => e.Reason == reason && e.Reference == reference, ct);

    public async Task AddAsync(LoyaltyEntry entry, CancellationToken ct = default)
        => await context.LoyaltyEntries.AddAsync(entry, ct);

    public async Task AddRangeAsync(IEnumerable<LoyaltyEntry> entries, CancellationToken ct = default)
        => await context.LoyaltyEntries.AddRangeAsync(entries, ct);

    public async Task<IReadOnlyList<LoyaltyTier>> ListTiersAsync(CancellationToken ct = default)
        => await context.LoyaltyTiers
            .OrderBy(t => t.MinSpend)
            .ToListAsync(ct);

    public Task<LoyaltyTier?> GetTierByIdAsync(LoyaltyTierId id, CancellationToken ct = default)
        => context.LoyaltyTiers.FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task AddTierAsync(LoyaltyTier tier, CancellationToken ct = default)
        => await context.LoyaltyTiers.AddAsync(tier, ct);

    public void UpdateTier(LoyaltyTier tier)
        => context.LoyaltyTiers.Update(tier);

    public async Task<decimal> GetEligibleSpendAsync(Guid userId, DateTime since, CancellationToken ct = default)
        => await context.Orders
            .AsNoTracking()
            .Where(o => o.UserId.Value == userId
                && o.CreatedAt >= since
                && (o.Status == Domain.Order.ValueObjects.OrderStatusValue.Paid
                    || o.Status == Domain.Order.ValueObjects.OrderStatusValue.Processing
                    || o.Status == Domain.Order.ValueObjects.OrderStatusValue.Shipped
                    || o.Status == Domain.Order.ValueObjects.OrderStatusValue.Delivered))
            .SumAsync(o => o.FinalAmount.Amount, ct);

    public async Task<IReadOnlyList<Guid>> ListUsersWithExpiringPointsAsync(
        DateTime now,
        CancellationToken ct = default)
        => await context.LoyaltyEntries
            .AsNoTracking()
            .Where(e => e.Bucket == PointsBucket.Available
                && e.Points > 0
                && e.ExpiresAt != null
                && e.ExpiresAt <= now)
            .Select(e => e.UserId)
            .Distinct()
            .ToListAsync(ct);
}

using Domain.Cart.Aggregates;
using Domain.Cart.Enum;
using Domain.Cart.Interfaces;
using Domain.Cart.ValueObjects;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;
using SharedKernel.Models;

namespace Infrastructure.Cart.Repositories;

public sealed class CartRecoveryJourneyRepository(DBContext context) : ICartRecoveryJourneyRepository
{
    public Task<CartRecoveryJourney?> GetByIdAsync(
        CartRecoveryJourneyId id,
        CancellationToken ct = default)
        => context.CartRecoveryJourneys.FirstOrDefaultAsync(j => j.Id == id, ct);

    public Task<CartRecoveryJourney?> GetActiveByCartIdAsync(
        CartId cartId,
        CancellationToken ct = default)
        => context.CartRecoveryJourneys
            .Where(j => j.CartId == cartId && j.Status == CartRecoveryJourneyStatus.Active)
            .OrderByDescending(j => j.CreatedAt)
            .FirstOrDefaultAsync(ct);

    public Task<bool> HasJourneySinceAsync(
        UserId userId,
        DateTime since,
        CancellationToken ct = default)
        => context.CartRecoveryJourneys.AnyAsync(
            j => j.UserId == userId && j.CreatedAt >= since, ct);

    public async Task AddAsync(CartRecoveryJourney journey, CancellationToken ct = default)
        => await context.CartRecoveryJourneys.AddAsync(journey, ct);

    public void Update(CartRecoveryJourney journey)
        => context.CartRecoveryJourneys.Update(journey);

    public async Task<PaginatedResult<EligibleCartCandidate>> GetEligibleCartsAsync(
        DateTime activityCutoff,
        DateTime journeyCutoff,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = context.Carts
            .AsNoTracking()
            .Where(c =>
                c.UserId != null
                && !c.IsCheckedOut
                && c.CartItems.Any()
                && c.User != null
                && c.User.IsActive
                && (c.UpdatedAt ?? c.CreatedAt) <= activityCutoff
                && !context.CartRecoveryJourneys.Any(j =>
                    j.CartId == c.Id && j.Status == CartRecoveryJourneyStatus.Active)
                && !context.CartRecoveryJourneys.Any(j =>
                    j.UserId == c.UserId && j.CreatedAt >= journeyCutoff)
                && !context.Orders.Any(o =>
                    o.UserId == c.UserId
                    && o.CreatedAt >= (c.UpdatedAt ?? c.CreatedAt)
                    && !o.IsDeleted
                    && o.Status != OrderStatusValue.Cancelled
                    && o.Status != OrderStatusValue.Expired
                    && o.Status != OrderStatusValue.Failed));

        var totalCount = await query.CountAsync(ct);

        var rows = await query
            .OrderBy(c => c.UpdatedAt ?? c.CreatedAt)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                CartId = c.Id,
                UserId = c.UserId!,
                LastActivityAt = c.UpdatedAt ?? c.CreatedAt
            })
            .ToListAsync(ct);

        var items = rows
            .Select(r => new EligibleCartCandidate(r.CartId, r.UserId, r.LastActivityAt))
            .ToList();

        return PaginatedResult<EligibleCartCandidate>.Create(items, totalCount, page, pageSize);
    }
}

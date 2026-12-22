using GiftCardEntity = global::Domain.GiftCard.Aggregates.GiftCard;
using Domain.GiftCard.Enums;
using Domain.GiftCard.Interfaces;
using Domain.GiftCard.ValueObjects;
using Domain.Order.ValueObjects;

namespace Infrastructure.GiftCard.Repositories;

public sealed class GiftCardRepository(DBContext context) : IGiftCardRepository
{
    public Task<GiftCardEntity?> GetByCodeHashAsync(string codeHash, CancellationToken ct = default)
        => context.GiftCards.FirstOrDefaultAsync(c => c.CodeHash == codeHash, ct);

    public Task<bool> ExistsForOrderAsync(OrderId orderId, CancellationToken ct = default)
        => context.GiftCards.AnyAsync(c => c.OrderId == orderId, ct);

    public async Task<IReadOnlyList<GiftCardEntity>> ListByOrderAsync(OrderId orderId, CancellationToken ct = default)
        => await context.GiftCards.Where(c => c.OrderId == orderId).ToListAsync(ct);

    public async Task<IReadOnlyList<GiftCardEntity>> ListExpiredAsync(DateTime now, int batchSize, CancellationToken ct = default)
        => await context.GiftCards
            .Where(c => c.Status == GiftCardStatus.Issued && c.ExpiresAt <= now)
            .OrderBy(c => c.ExpiresAt)
            .Take(batchSize)
            .ToListAsync(ct);

    public async Task AddAsync(GiftCardEntity card, CancellationToken ct = default)
        => await context.GiftCards.AddAsync(card, ct);

    public void Update(GiftCardEntity card)
        => context.GiftCards.Update(card);
}

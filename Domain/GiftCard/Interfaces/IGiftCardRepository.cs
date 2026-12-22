using Domain.Order.ValueObjects;
using GiftCardEntity = global::Domain.GiftCard.Aggregates.GiftCard;

namespace Domain.GiftCard.Interfaces;

public interface IGiftCardRepository
{
    Task<GiftCardEntity?> GetByCodeHashAsync(string codeHash, CancellationToken ct = default);

    Task<bool> ExistsForOrderAsync(OrderId orderId, CancellationToken ct = default);

    Task<IReadOnlyList<GiftCardEntity>> ListByOrderAsync(OrderId orderId, CancellationToken ct = default);

    Task<IReadOnlyList<GiftCardEntity>> ListExpiredAsync(DateTime now, int batchSize, CancellationToken ct = default);

    Task AddAsync(GiftCardEntity card, CancellationToken ct = default);

    void Update(GiftCardEntity card);
}

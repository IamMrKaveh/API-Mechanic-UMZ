using Domain.Order.ValueObjects;
using Domain.Referral.Aggregates;
using Domain.Referral.Enums;
using Domain.User.ValueObjects;

namespace Domain.Referral.Interfaces;

public interface IReferralRepository
{
    Task<ReferralRelation?> GetByRefereeUserIdAsync(UserId refereeUserId, CancellationToken ct = default);

    Task<ReferralRelation?> GetByQualifiedOrderIdAsync(OrderId orderId, CancellationToken ct = default);

    Task<bool> ExistsByRefereeUserIdAsync(UserId refereeUserId, CancellationToken ct = default);

    Task<bool> HasRelationBetweenAsync(UserId referrerUserId, UserId refereeUserId, CancellationToken ct = default);

    Task<int> CountRewardedSinceAsync(UserId referrerUserId, DateTime since, CancellationToken ct = default);

    Task<IReadOnlyList<ReferralRelation>> ListByReferrerAsync(UserId referrerUserId, CancellationToken ct = default);

    Task AddAsync(ReferralRelation relation, CancellationToken ct = default);

    void Update(ReferralRelation relation);
}

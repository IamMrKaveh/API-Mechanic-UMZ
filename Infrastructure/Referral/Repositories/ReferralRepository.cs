using Domain.Order.ValueObjects;
using Domain.Referral.Aggregates;
using Domain.Referral.Enums;
using Domain.Referral.Interfaces;
using Domain.User.ValueObjects;

namespace Infrastructure.Referral.Repositories;

public sealed class ReferralRepository(DBContext context) : IReferralRepository
{
    public Task<ReferralRelation?> GetByRefereeUserIdAsync(UserId refereeUserId, CancellationToken ct = default)
        => context.ReferralRelations.FirstOrDefaultAsync(r => r.RefereeUserId == refereeUserId, ct);

    public Task<ReferralRelation?> GetByQualifiedOrderIdAsync(OrderId orderId, CancellationToken ct = default)
        => context.ReferralRelations.FirstOrDefaultAsync(r => r.QualifiedOrderId == orderId, ct);

    public Task<bool> ExistsByRefereeUserIdAsync(UserId refereeUserId, CancellationToken ct = default)
        => context.ReferralRelations.AnyAsync(r => r.RefereeUserId == refereeUserId, ct);

    public Task<bool> HasRelationBetweenAsync(UserId referrerUserId, UserId refereeUserId, CancellationToken ct = default)
        => context.ReferralRelations.AnyAsync(
            r => r.ReferrerUserId == referrerUserId && r.RefereeUserId == refereeUserId, ct);

    public Task<int> CountRewardedSinceAsync(UserId referrerUserId, DateTime since, CancellationToken ct = default)
        => context.ReferralRelations.CountAsync(
            r => r.ReferrerUserId == referrerUserId
                 && r.Status == ReferralStatus.Rewarded
                 && r.RewardedAt >= since, ct);

    public async Task<IReadOnlyList<ReferralRelation>> ListByReferrerAsync(UserId referrerUserId, CancellationToken ct = default)
        => await context.ReferralRelations
            .AsNoTracking()
            .Where(r => r.ReferrerUserId == referrerUserId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

    public async Task AddAsync(ReferralRelation relation, CancellationToken ct = default)
        => await context.ReferralRelations.AddAsync(relation, ct);

    public void Update(ReferralRelation relation)
        => context.ReferralRelations.Update(relation);
}

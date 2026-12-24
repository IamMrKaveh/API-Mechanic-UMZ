using Application.Loyalty.Contracts;
using Application.Loyalty.Features.Commands;
using Application.Loyalty.Features.Shared;
using Application.Loyalty.Options;
using Domain.Loyalty.Enums;
using Domain.Loyalty.Services;
using Microsoft.Extensions.Options;
using SharedKernel.Abstractions.Interfaces;

namespace Infrastructure.Loyalty.QueryServices;

public sealed class LoyaltyQueryService(
    DBContext context,
    IDateTimeProvider dateTimeProvider,
    IOptions<LoyaltyOptions> options) : ILoyaltyQueryService
{
    private readonly LoyaltyOptions _options = options.Value;

    public async Task<LoyaltyAccountDto> GetAccountAsync(Guid userId, CancellationToken ct = default)
    {
        var now = dateTimeProvider.UtcNow;
        var entries = await context.LoyaltyEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .ToListAsync(ct);

        var tiers = await context.LoyaltyTiers
            .AsNoTracking()
            .Where(t => t.IsActive)
            .OrderByDescending(t => t.MinSpend)
            .ToListAsync(ct);

        var since = now.AddMonths(-_options.TierWindowMonths);
        var spend = await context.Orders
            .AsNoTracking()
            .Where(o => o.UserId.Value == userId && o.CreatedAt >= since)
            .Select(o => new { o.Status, Amount = o.FinalAmount.Amount })
            .ToListAsync(ct);

        var eligibleSpend = spend
            .Where(o => o.Status == Domain.Order.ValueObjects.OrderStatusValue.Paid
                || o.Status == Domain.Order.ValueObjects.OrderStatusValue.Processing
                || o.Status == Domain.Order.ValueObjects.OrderStatusValue.Shipped
                || o.Status == Domain.Order.ValueObjects.OrderStatusValue.Delivered)
            .Sum(o => o.Amount);

        var tier = tiers.FirstOrDefault(t => t.MinSpend <= eligibleSpend);

        var nextExpiry = entries
            .Where(e => e.Bucket == PointsBucket.Available && e.Points > 0 && e.ExpiresAt != null)
            .OrderBy(e => e.ExpiresAt)
            .Select(e => e.ExpiresAt)
            .FirstOrDefault();

        return new LoyaltyAccountDto
        {
            UserId = userId,
            AvailablePoints = LoyaltyLedger.Available(entries),
            PendingPoints = LoyaltyLedger.Pending(entries),
            ExpiringPoints = LoyaltyLedger.ExpiringWithin(entries, now, TimeSpan.FromDays(30)),
            NextExpiryAt = nextExpiry,
            EligibleSpend = eligibleSpend,
            PointValue = _options.PointValue,
            MaxRedemptionPercentage = _options.MaxRedemptionPercentage,
            Tier = tier is null ? null : LoyaltyMapper.ToDto(tier)
        };
    }

    public async Task<IReadOnlyList<LoyaltyTierDto>> GetTiersAsync(CancellationToken ct = default)
    {
        var tiers = await context.LoyaltyTiers
            .AsNoTracking()
            .OrderBy(t => t.MinSpend)
            .ToListAsync(ct);

        return tiers.Select(LoyaltyMapper.ToDto).ToList();
    }

    public async Task<IReadOnlyList<LoyaltyEntryDto>> GetHistoryAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var entries = await context.LoyaltyEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return entries.Select(LoyaltyMapper.ToDto).ToList();
    }
}

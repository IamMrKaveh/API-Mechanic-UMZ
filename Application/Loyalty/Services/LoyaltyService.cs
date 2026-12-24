using Application.Loyalty.Contracts;
using Application.Loyalty.Features.Commands;
using Application.Loyalty.Features.Shared;
using Application.Loyalty.Options;
using Domain.Loyalty.Aggregates;
using Domain.Loyalty.Entities;
using Domain.Loyalty.Enums;
using Domain.Loyalty.Interfaces;
using Domain.Loyalty.Services;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Loyalty.Services;

public sealed class LoyaltyService(
    ILoyaltyRepository repository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider,
    IOptions<LoyaltyOptions> options) : ILoyaltyService
{
    private readonly LoyaltyOptions _options = options.Value;

    public async Task<ServiceResult> EarnForOrderAsync(
        Guid orderId,
        Guid userId,
        decimal eligibleAmount,
        CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult.Success();

        var reference = orderId.ToString();
        if (await repository.ExistsAsync(LoyaltyEntryReason.Earn, reference, ct))
            return ServiceResult.Success();

        var tier = await ResolveTierAsync(userId, ct);
        var points = LoyaltyLedger.EarnedPoints(
            eligibleAmount,
            _options.PointValue,
            tier?.EarnMultiplier ?? 1m);

        if (points <= 0)
            return ServiceResult.Success();

        var now = dateTimeProvider.UtcNow;
        await repository.AddAsync(
            LoyaltyEntry.Create(
                userId,
                LoyaltyEntryReason.Earn,
                reference,
                PointsBucket.Pending,
                points,
                now,
                orderId),
            ct);

        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> ReleaseForOrderAsync(Guid orderId, CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult.Success();

        var reference = orderId.ToString();
        if (await repository.ExistsAsync(LoyaltyEntryReason.Release, reference, ct))
            return ServiceResult.Success();

        var entries = await repository.ListByOrderAsync(orderId, ct);
        var pending = entries
            .Where(e => e.Bucket == PointsBucket.Pending)
            .Sum(e => e.Points);

        if (pending <= 0)
            return ServiceResult.Success();

        var userId = entries.First().UserId;
        var now = dateTimeProvider.UtcNow;
        var expiresAt = now.AddDays(_options.PointsExpiryDays);

        await repository.AddRangeAsync(
            [
                LoyaltyEntry.Create(
                    userId,
                    LoyaltyEntryReason.Release,
                    reference,
                    PointsBucket.Available,
                    pending,
                    now,
                    orderId,
                    expiresAt: expiresAt),
                LoyaltyEntry.Create(
                    userId,
                    LoyaltyEntryReason.ReleasePending,
                    reference,
                    PointsBucket.Pending,
                    -pending,
                    now,
                    orderId)
            ],
            ct);

        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<LoyaltyRedemptionPreview>> PreviewRedemptionAsync(
        Guid userId,
        int requestedPoints,
        decimal amountAfterDiscounts,
        CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult<LoyaltyRedemptionPreview>.Success(new LoyaltyRedemptionPreview(0, 0m));

        var capped = LoyaltyLedger.CappedPoints(
            requestedPoints,
            amountAfterDiscounts,
            _options.PointValue,
            _options.MaxRedemptionPercentage);

        if (capped <= 0)
            return ServiceResult<LoyaltyRedemptionPreview>.Success(new LoyaltyRedemptionPreview(0, 0m));

        var entries = await repository.ListByUserAsync(userId, ct);
        if (LoyaltyLedger.Available(entries) < capped)
            return ServiceResult<LoyaltyRedemptionPreview>.Failure(
                "موجودی امتیاز برای این خرید کافی نیست.",
                ErrorType.BusinessRule);

        return ServiceResult<LoyaltyRedemptionPreview>.Success(
            new LoyaltyRedemptionPreview(capped, LoyaltyLedger.RedemptionAmount(capped, _options.PointValue)));
    }

    public async Task<ServiceResult<int>> RedeemAsync(
        Guid userId,
        Guid orderId,
        int requestedPoints,
        decimal amountAfterDiscounts,
        CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult<int>.Success(0);

        var capped = LoyaltyLedger.CappedPoints(
            requestedPoints,
            amountAfterDiscounts,
            _options.PointValue,
            _options.MaxRedemptionPercentage);

        if (capped <= 0)
            return ServiceResult<int>.Success(0);

        var reference = orderId.ToString();
        if (await repository.ExistsAsync(LoyaltyEntryReason.Redeem, reference, ct))
            return ServiceResult<int>.Success(0);

        var entries = await repository.ListByUserAsync(userId, ct);
        var available = LoyaltyLedger.Available(entries);

        if (available < capped)
            return ServiceResult<int>.Failure("موجودی امتیاز برای این خرید کافی نیست.", ErrorType.BusinessRule);

        var now = dateTimeProvider.UtcNow;
        await repository.AddAsync(
            LoyaltyEntry.Create(
                userId,
                LoyaltyEntryReason.Redeem,
                reference,
                PointsBucket.Available,
                -capped,
                now,
                orderId),
            ct);

        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult<int>.Success(capped);
    }

    public async Task<ServiceResult> ReleaseRedemptionAsync(Guid orderId, CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult.Success();

        var reference = orderId.ToString();
        var entries = await repository.ListByOrderAsync(orderId, ct);
        var redeemed = entries
            .Where(e => e.Reason == LoyaltyEntryReason.Redeem)
            .Sum(e => -e.Points);

        if (redeemed <= 0)
            return ServiceResult.Success();

        var userId = entries.First(e => e.Reason == LoyaltyEntryReason.Redeem).UserId;
        var now = dateTimeProvider.UtcNow;

        await repository.AddAsync(
            LoyaltyEntry.Create(
                userId,
                LoyaltyEntryReason.Reverse,
                $"{reference}:redeem",
                PointsBucket.Available,
                redeemed,
                now,
                orderId,
                "آزادسازی امتیاز رزروشده"),
            ct);

        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> ReverseForOrderAsync(
        Guid orderId,
        decimal ratio,
        CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult.Success();

        if (ratio <= 0)
            return ServiceResult.Success();

        var normalized = Math.Min(ratio, 1m);
        var reference = orderId.ToString();
        var entries = await repository.ListByOrderAsync(orderId, ct);
        if (entries.Count == 0)
            return ServiceResult.Success();

        var userId = entries.First().UserId;
        var now = dateTimeProvider.UtcNow;

        var pending = entries.Where(e => e.Bucket == PointsBucket.Pending).Sum(e => e.Points);
        var available = entries
            .Where(e => e.Bucket == PointsBucket.Available
                && e.Reason is LoyaltyEntryReason.Release or LoyaltyEntryReason.Reverse)
            .Sum(e => e.Points);

        var pendingReversal = (int)Math.Round(pending * normalized, MidpointRounding.AwayFromZero);
        var availableReversal = (int)Math.Round(available * normalized, MidpointRounding.AwayFromZero);

        var toAdd = new List<LoyaltyEntry>();

        if (pendingReversal > 0)
            toAdd.Add(LoyaltyEntry.Create(
                userId,
                LoyaltyEntryReason.Reverse,
                $"{reference}:pending",
                PointsBucket.Pending,
                -pendingReversal,
                now,
                orderId,
                "بازگشت امتیاز در انتظار"));

        if (availableReversal > 0)
            toAdd.Add(LoyaltyEntry.Create(
                userId,
                LoyaltyEntryReason.Reverse,
                $"{reference}:available",
                PointsBucket.Available,
                -availableReversal,
                now,
                orderId,
                "بازگشت امتیاز آزاد"));

        if (toAdd.Count == 0)
            return ServiceResult.Success();

        await repository.AddRangeAsync(toAdd, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> ExpireAsync(Guid userId, CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult.Success();

        var now = dateTimeProvider.UtcNow;
        var entries = await repository.ListByUserAsync(userId, ct);
        var expired = LoyaltyLedger.ExpiredEntries(entries, now);
        if (expired.Count == 0)
            return ServiceResult.Success();

        var toAdd = expired
            .Select(entry => LoyaltyEntry.Create(
                userId,
                LoyaltyEntryReason.Expire,
                entry.Id.Value.ToString(),
                PointsBucket.Available,
                -entry.Points,
                now,
                entry.OrderId,
                "انقضای امتیاز"))
            .ToList();

        await repository.AddRangeAsync(toAdd, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> AdjustAsync(
        Guid userId,
        int points,
        string reason,
        CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult.Failure("قابلیت باشگاه مشتریان غیرفعال است.");

        if (string.IsNullOrWhiteSpace(reason))
            return ServiceResult.Validation("علت تعدیل امتیاز الزامی است.");

        if (points == 0)
            return ServiceResult.Validation("مقدار تعدیل نمی‌تواند صفر باشد.");

        var entries = await repository.ListByUserAsync(userId, ct);
        var available = LoyaltyLedger.Available(entries);

        if (available + points < 0)
            return ServiceResult.Failure("موجودی امتیاز نمی‌تواند منفی شود.", ErrorType.BusinessRule);

        var now = dateTimeProvider.UtcNow;
        await repository.AddAsync(
            LoyaltyEntry.Create(
                userId,
                LoyaltyEntryReason.Adjust,
                Guid.NewGuid().ToString(),
                PointsBucket.Available,
                points,
                now,
                note: reason,
                expiresAt: points > 0 ? now.AddDays(_options.PointsExpiryDays) : null),
            ct);

        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<LoyaltyTierDto?> GetTierForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var tier = await ResolveTierAsync(userId, ct);

        return tier is null ? null : LoyaltyMapper.ToDto(tier);
    }

    public async Task<int> GetEarlyAccessHoursAsync(Guid? userId, CancellationToken ct = default)
    {
        if (userId is null || !await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return 0;

        var tier = await ResolveTierAsync(userId.Value, ct);

        return tier?.EarlyCampaignAccessHours ?? 0;
    }

    public async Task<bool> HasFreeShippingAsync(Guid userId, CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return false;

        var tier = await ResolveTierAsync(userId, ct);

        return tier?.FreeShipping ?? false;
    }

    private async Task<LoyaltyTier?> ResolveTierAsync(Guid userId, CancellationToken ct)
    {
        var tiers = await repository.ListTiersAsync(ct);
        var active = tiers.Where(t => t.IsActive).ToList();
        if (active.Count == 0)
            return null;

        var since = dateTimeProvider.UtcNow.AddMonths(-_options.TierWindowMonths);
        var spend = await repository.GetEligibleSpendAsync(userId, since, ct);

        return active
            .Where(t => t.MinSpend <= spend)
            .OrderByDescending(t => t.MinSpend)
            .FirstOrDefault();
    }
}

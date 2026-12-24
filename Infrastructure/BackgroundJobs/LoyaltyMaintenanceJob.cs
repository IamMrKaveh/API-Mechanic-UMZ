using Application.Loyalty.Contracts;
using Application.Loyalty.Options;
using Domain.Loyalty.Enums;
using Infrastructure.BackgroundJobs.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Infrastructure.BackgroundJobs;

public sealed class LoyaltyMaintenanceJob(
    IServiceScopeFactory scopeFactory,
    ILogger<LoyaltyMaintenanceJob> logger)
    : DistributedLockedBackgroundService(scopeFactory, logger)
{
    protected override string LockKey => "jobs:loyalty-maintenance";

    protected override TimeSpan Interval => TimeSpan.FromHours(1);

    protected override async Task ExecuteInsideLockAsync(IServiceProvider services, CancellationToken ct)
    {
        var featureManager = services.GetRequiredService<IFeatureManager>();
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return;

        var loyalty = services.GetRequiredService<ILoyaltyService>();
        var context = services.GetRequiredService<DBContext>();
        var options = services.GetRequiredService<IOptions<LoyaltyOptions>>().Value;
        var now = DateTime.UtcNow;

        var releasableOrders = await context.Orders
            .AsNoTracking()
            .Where(o => o.Status == Domain.Order.ValueObjects.OrderStatusValue.Delivered
                && o.DeliveredAt != null
                && o.DeliveredAt <= now.AddDays(-options.ReturnWindowDays))
            .Select(o => o.Id.Value)
            .Take(200)
            .ToListAsync(ct);

        foreach (var orderId in releasableOrders)
            await loyalty.ReleaseForOrderAsync(orderId, ct);

        var usersWithExpiringPoints = await context.LoyaltyEntries
            .AsNoTracking()
            .Where(e => e.Bucket == PointsBucket.Available
                && e.Points > 0
                && e.ExpiresAt != null
                && e.ExpiresAt <= now)
            .Select(e => e.UserId)
            .Distinct()
            .Take(200)
            .ToListAsync(ct);

        foreach (var userId in usersWithExpiringPoints)
            await loyalty.ExpireAsync(userId, ct);
    }
}

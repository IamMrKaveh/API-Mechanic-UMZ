using Domain.Campaign.Interfaces;
using Infrastructure.BackgroundJobs.Common;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Infrastructure.BackgroundJobs;

public sealed class CampaignWindowJob(
    IServiceScopeFactory scopeFactory,
    ILogger<CampaignWindowJob> logger)
    : DistributedLockedBackgroundService(scopeFactory, logger)
{
    protected override string LockKey => "jobs:campaign-window";

    protected override TimeSpan Interval => TimeSpan.FromMinutes(1);

    protected override async Task ExecuteInsideLockAsync(IServiceProvider services, CancellationToken ct)
    {
        var featureManager = services.GetRequiredService<IFeatureManager>();
        if (!await featureManager.IsEnabledAsync(FeatureFlags.FlashSales))
            return;

        var repository = services.GetRequiredService<ICampaignRepository>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var now = DateTime.UtcNow;

        var dueToStart = await repository.ListDueToStartAsync(now, ct);
        foreach (var campaign in dueToStart)
        {
            campaign.MarkStarted(now);
            repository.Update(campaign);
        }

        var dueToEnd = await repository.ListDueToEndAsync(now, ct);
        foreach (var campaign in dueToEnd)
        {
            campaign.MarkEnded(now);
            repository.Update(campaign);
        }

        if (dueToStart.Count > 0 || dueToEnd.Count > 0)
            await unitOfWork.SaveChangesAsync(ct);
    }
}

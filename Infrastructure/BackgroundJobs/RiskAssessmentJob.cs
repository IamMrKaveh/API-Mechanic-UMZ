using Application.Risk.Contracts;
using Infrastructure.BackgroundJobs.Common;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Infrastructure.BackgroundJobs;

public sealed class RiskAssessmentJob(
    IServiceScopeFactory scopeFactory,
    ILogger<RiskAssessmentJob> logger)
    : DistributedLockedBackgroundService(scopeFactory, logger)
{
    protected override string LockKey => "jobs:risk-assessment";

    protected override TimeSpan Interval => TimeSpan.FromMinutes(10);

    protected override async Task ExecuteInsideLockAsync(IServiceProvider services, CancellationToken ct)
    {
        var featureManager = services.GetRequiredService<IFeatureManager>();
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return;

        var riskService = services.GetRequiredService<IOrderRiskService>();

        await riskService.RetryPendingAsync(ct);
        await riskService.TrainShadowModelIfDueAsync(ct);
        await riskService.PurgeExpiredAsync(ct);
    }
}

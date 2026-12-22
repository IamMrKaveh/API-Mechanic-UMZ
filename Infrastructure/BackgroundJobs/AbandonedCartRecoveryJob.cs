using Application.Cart.Features.Commands.ProcessCartRecoveryBatch;
using Application.Cart.Options;
using Infrastructure.BackgroundJobs.Common;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Infrastructure.BackgroundJobs;

public sealed class AbandonedCartRecoveryJob(
    IServiceScopeFactory scopeFactory,
    ILogger<AbandonedCartRecoveryJob> logger,
    IOptions<CartRecoveryOptions> options)
    : DistributedLockedBackgroundService(scopeFactory, logger)
{
    private readonly CartRecoveryOptions _options = options.Value;

    protected override string LockKey => "jobs:abandoned-cart-recovery";

    protected override TimeSpan Interval => TimeSpan.FromMinutes(_options.CheckIntervalMinutes);

    protected override TimeSpan LockExpiry => TimeSpan.FromMinutes(Math.Max(5, _options.CheckIntervalMinutes));

    protected override async Task ExecuteInsideLockAsync(IServiceProvider services, CancellationToken ct)
    {
        var featureManager = services.GetRequiredService<IFeatureManager>();
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AbandonedCartRecovery))
            return;

        var sender = services.GetRequiredService<ISender>();
        await sender.Send(new ProcessCartRecoveryBatchCommand(_options.BatchSize), ct);
    }
}

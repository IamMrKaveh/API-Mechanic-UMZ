using Application.Assistant.Contracts;
using Infrastructure.BackgroundJobs.Common;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Infrastructure.BackgroundJobs;

public sealed class AssistantRetentionJob(
    IServiceScopeFactory scopeFactory,
    ILogger<AssistantRetentionJob> logger)
    : DistributedLockedBackgroundService(scopeFactory, logger)
{
    protected override string LockKey => "jobs:assistant-retention";

    protected override TimeSpan Interval => TimeSpan.FromHours(1);

    protected override async Task ExecuteInsideLockAsync(IServiceProvider services, CancellationToken ct)
    {
        var featureManager = services.GetRequiredService<IFeatureManager>();
        if (!await featureManager.IsEnabledAsync(FeatureFlags.AiAssistant))
            return;

        var chatService = services.GetRequiredService<IAssistantChatService>();
        await chatService.PurgeExpiredAsync(ct);
    }
}

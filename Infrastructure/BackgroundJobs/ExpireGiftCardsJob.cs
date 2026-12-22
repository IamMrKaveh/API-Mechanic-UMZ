using Application.GiftCard.Options;
using Domain.GiftCard.Enums;
using Domain.GiftCard.Interfaces;
using Infrastructure.BackgroundJobs.Common;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Infrastructure.BackgroundJobs;

public sealed class ExpireGiftCardsJob(
    IServiceScopeFactory scopeFactory,
    ILogger<ExpireGiftCardsJob> logger,
    IOptions<GiftCardOptions> options)
    : DistributedLockedBackgroundService(scopeFactory, logger)
{
    private readonly GiftCardOptions _options = options.Value;

    protected override string LockKey => "jobs:gift-card-expiry";

    protected override TimeSpan Interval => TimeSpan.FromHours(24);

    protected override async Task ExecuteInsideLockAsync(IServiceProvider services, CancellationToken ct)
    {
        var featureManager = services.GetRequiredService<IFeatureManager>();
        if (!await featureManager.IsEnabledAsync(FeatureFlags.GiftCards))
            return;

        var repository = services.GetRequiredService<IGiftCardRepository>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var now = DateTime.UtcNow;

        var expired = await repository.ListExpiredAsync(now, _options.ExpireBatchSize, ct);
        foreach (var card in expired)
        {
            card.Expire(now);
            repository.Update(card);
        }

        if (expired.Count > 0)
            await unitOfWork.SaveChangesAsync(ct);
    }
}
